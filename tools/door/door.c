// The only way out for the part of a build that downloads packages. The sandbox it runs in has no internet at all. This
// opens a proxy inside of it, on a port that nothing outside can see, tells a program about it and starts that. Every
// connection to that proxy goes through a channel to SourceBK, which looks at where it wants to go.
//
// door <channel> <program> <the whole line to start it with, beginning with its name>
//
// Nothing is decided in here: whatever a program does to this one, it still only gets what SourceBK lets through.
#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#include <winsock2.h>
#include <windows.h>
typedef HANDLE channel;
#define NONE INVALID_HANDLE_VALUE
#else
#include <arpa/inet.h>
#include <netinet/in.h>
#include <pthread.h>
#include <signal.h>
#include <sys/socket.h>
#include <sys/un.h>
#include <sys/wait.h>
#include <unistd.h>
typedef int SOCKET;
typedef int channel;
#define INVALID_SOCKET -1
#define NONE -1
#define closesocket close
#define SD_SEND SHUT_WR
#endif
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define ROOM 65536

typedef struct { SOCKET socket; channel out; } line;

#ifdef _WIN32
static wchar_t name[256];

// Two at once on the same channel, one that reads and one that writes, only works if neither waits inside of Windows.
static int transfer(channel out, char* bytes, int count, int write) {
  OVERLAPPED at = {0};
  DWORD done = 0;
  at.hEvent = CreateEventW(0, TRUE, FALSE, 0);
  BOOL ok = write ? WriteFile(out, bytes, count, 0, &at) : ReadFile(out, bytes, count, 0, &at);
  if (ok || GetLastError() == ERROR_IO_PENDING) ok = GetOverlappedResult(out, &at, &done, TRUE);
  CloseHandle(at.hEvent);
  return ok ? (int)done : 0;
}

static channel reach(void) {
  for (int i = 0; i < 100; i++) {
    channel out = CreateFileW(name, GENERIC_READ | FILE_WRITE_DATA, 0, 0, OPEN_EXISTING, FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_ANONYMOUS, 0);
    if (out != NONE || GetLastError() != ERROR_PIPE_BUSY) return out;
    if (!WaitNamedPipeW(name, 100)) Sleep(20);
  }
  return NONE;
}
static void finish(channel out) { CancelIoEx(out, 0); }
static void drop(channel out) { CloseHandle(out); }
#else
static char name[108];

static int transfer(channel out, char* bytes, int count, int write) { ssize_t done = write ? send(out, bytes, count, MSG_NOSIGNAL) : recv(out, bytes, count, 0); return done > 0 ? (int)done : 0; }
static channel reach(void) {
  struct sockaddr_un at = { .sun_family = AF_UNIX };
  strcpy(at.sun_path, name);
  channel out = socket(AF_UNIX, SOCK_STREAM, 0);
  if (connect(out, (struct sockaddr*)&at, sizeof at) == 0) return out;
  close(out);
  return NONE;
}
static void finish(channel out) { shutdown(out, SHUT_RDWR); }
static void drop(channel out) { close(out); }
#endif

// From SourceBK to the program.
static
#ifdef _WIN32
DWORD WINAPI
#else
void*
#endif
back(void* given) {
  line* one = given;
  char* room = malloc(ROOM);
  int got;
  while (room && (got = transfer(one->out, room, ROOM, 0)) > 0)
    for (int at = 0, sent; at < got; at += sent) if ((sent = send(one->socket, room + at, got - at, 0)) <= 0) goto over;
over:
  free(room);
  shutdown(one->socket, SD_SEND);
  return 0;
}

// And the other way around.
static
#ifdef _WIN32
DWORD WINAPI
#else
void*
#endif
serve(void* given) {
  line one = { (SOCKET)(size_t)given, reach() };
  if (one.out != NONE) {
#ifdef _WIN32
    HANDLE other = CreateThread(0, 0, back, &one, 0, 0);
#else
    pthread_t other;
    pthread_create(&other, 0, back, &one);
#endif
    char* room = malloc(ROOM);
    int got;
    while (room && (got = recv(one.socket, room, ROOM, 0)) > 0)
      for (int at = 0, sent; at < got; at += sent) if ((sent = transfer(one.out, room + at, got - at, 1)) <= 0) goto over;
over:
    free(room);
    finish(one.out);
#ifdef _WIN32
    WaitForSingleObject(other, INFINITE);
    CloseHandle(other);
#else
    pthread_join(other, 0);
#endif
    drop(one.out);
  }
  closesocket(one.socket);
  return 0;
}

static SOCKET door;
static
#ifdef _WIN32
DWORD WINAPI
#else
void*
#endif
wait_for_them(void* nothing) {
  (void)nothing;
  for (;;) {
    SOCKET came = accept(door, 0, 0);
    if (came == INVALID_SOCKET) return 0;
#ifdef _WIN32
    HANDLE one = CreateThread(0, 0, serve, (void*)(size_t)came, 0, 0);
    if (one) CloseHandle(one); else closesocket(came);
#else
    pthread_t one;
    if (pthread_create(&one, 0, serve, (void*)(size_t)came) == 0) pthread_detach(one); else closesocket(came);
#endif
  }
}

static int fail(const char* what) {
#ifdef _WIN32
  fprintf(stderr, "The way out of the sandbox didn't open: %s (%lu)\n", what, GetLastError());
#else
  perror(what);
#endif
  return 125;
}

// The port is Windows' choice, so two builds never want the same one.
static int listen_here(void) {
  struct sockaddr_in at = {0};
  at.sin_family = AF_INET;
  at.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
#ifdef _WIN32
  int size = sizeof at;
#else
  socklen_t size = sizeof at;
#endif
  door = socket(AF_INET, SOCK_STREAM, 0);
  if (door == INVALID_SOCKET || bind(door, (struct sockaddr*)&at, sizeof at) != 0 || listen(door, 64) != 0 || getsockname(door, (struct sockaddr*)&at, &size) != 0) return 0;
  return ntohs(at.sin_port);
}

static const char* const told[] = { "HTTP_PROXY", "HTTPS_PROXY", "http_proxy", "https_proxy", "npm_config_proxy", "npm_config_https_proxy", "YARN_HTTP_PROXY", "YARN_HTTPS_PROXY" };
#define TOLD (int)(sizeof told / sizeof *told)

#ifdef _WIN32
// Skips one word the way Windows programs take a line apart.
static wchar_t* next(wchar_t* at) {
  int quoted = 0;
  while (*at && (quoted || (*at != L' ' && *at != L'\t'))) {
    int slashes = 0;
    while (*at == L'\\') { at++; slashes++; }
    if (*at == L'"') { if (slashes % 2 == 0) quoted = !quoted; at++; }
    else if (slashes == 0 && *at) at++;
  }
  while (*at == L' ' || *at == L'\t') at++;
  return at;
}

int wmain(int count, wchar_t** words) {
  if (count < 4 || wcslen(words[1]) > 200 || wcslen(words[2]) == 0) return fail("used wrongly");
  swprintf(name, 256, L"\\\\.\\pipe\\%s", words[1]);
  WSADATA about;
  if (WSAStartup(MAKEWORD(2, 2), &about) != 0) return fail("no network");
  int port = listen_here();
  if (!port) { SetLastError(WSAGetLastError()); return fail("no port"); }
  // Whatever is started from here on must not hold on to it.
  SetHandleInformation((HANDLE)door, HANDLE_FLAG_INHERIT, 0);
  wchar_t where[64];
  swprintf(where, 64, L"http://127.0.0.1:%d", port);
  for (int i = 0; i < TOLD; i++) { wchar_t key[40]; swprintf(key, 40, L"%hs", told[i]); SetEnvironmentVariableW(key, where); }
  CloseHandle(CreateThread(0, 0, wait_for_them, 0, 0, 0));

  // The line stays as it is, with everything that's quoted in it.
  wchar_t* line = next(next(next(GetCommandLineW())));
  STARTUPINFOW info = { .cb = sizeof info, .dwFlags = STARTF_USESTDHANDLES, .hStdInput = GetStdHandle(STD_INPUT_HANDLE), .hStdOutput = GetStdHandle(STD_OUTPUT_HANDLE), .hStdError = GetStdHandle(STD_ERROR_HANDLE) };
  PROCESS_INFORMATION started;
  if (!CreateProcessW(words[2], line, 0, 0, TRUE, CREATE_NO_WINDOW, 0, 0, &info, &started)) return fail("couldn't start the program");
  WaitForSingleObject(started.hProcess, INFINITE);
  DWORD code = 1;
  GetExitCodeProcess(started.hProcess, &code);
  ExitProcess(code);
}
#else
int main(int count, char** words) {
  if (count < 4 || strlen(words[1]) >= sizeof name || words[2][0] == 0) return fail("used wrongly");
  strcpy(name, words[1]);
  signal(SIGPIPE, SIG_IGN);
  int port = listen_here();
  if (!port) return fail("no port");
  char where[64];
  snprintf(where, 64, "http://127.0.0.1:%d", port);
  for (int i = 0; i < TOLD; i++) setenv(told[i], where, 1);
  pid_t child = fork(); // Before there's a second thread.
  if (child == 0) { signal(SIGPIPE, SIG_DFL); close(door); execv(words[2], words + 3); _exit(fail(words[2])); }
  pthread_t one;
  pthread_create(&one, 0, wait_for_them, 0);
  int how = 0;
  if (child < 0 || waitpid(child, &how, 0) < 0) return fail("couldn't start the program");
  return WIFEXITED(how) ? WEXITSTATUS(how) : 128 + WTERMSIG(how);
}
#endif
