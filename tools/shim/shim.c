/*
 * Stands in for a command line tool in the one folder that every terminal looks into. "rgbasm.exe" there is a copy of this,
 * and "rgbasm.shim" next to it says in its first line where the real one is. It gets the same words, the same input and
 * output, and its code is passed on.
 *
 * A link or a second copy of the tool wouldn't do: it would look for its libraries and files in the wrong folder. A script
 * wouldn't either: many programs only look for an .exe, and Ctrl+C would ask about the script.
 */
#define WIN32_LEAN_AND_MEAN
#define UNICODE
#define _UNICODE
#include <windows.h>
#include <stdio.h>

#define LONG 32768

static wchar_t self[LONG], target[LONG], line[LONG];
static char text[LONG * 3];

static BOOL WINAPI ignore(DWORD what) { (void)what; return TRUE; } /* The tool gets it, too, and decides. */

static int fail(const char *what) {
    fprintf(stderr, "SourceBK: %s\n", what);
    return 127;
}

/* What was typed after the name. Windows splits the words, so they have to go on exactly as they are. */
static const wchar_t *words(const wchar_t *all) {
    if (*all == L'"') {
        for (all++; *all && *all != L'"'; all++) { }
        if (*all) all++;
    }
    while (*all && *all != L' ' && *all != L'\t') all++;
    return all;
}

int main(void) {
    DWORD length = GetModuleFileNameW(NULL, self, LONG), got = 0;
    if (length < 5 || length >= LONG - 1) return fail("this command's own folder isn't known.");
    lstrcpyW(self + length - 4, L".shim");
    HANDLE note = CreateFileW(self, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, 0, NULL);
    if (note == INVALID_HANDLE_VALUE) return fail("the note that says where this command is isn't there.");
    BOOL good = ReadFile(note, text, sizeof text - 1, &got, NULL);
    CloseHandle(note);
    if (!good) return fail("the note that says where this command is can't be read.");
    text[got] = 0;
    text[strcspn(text, "\r\n")] = 0;
    if (!MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, text, -1, target, LONG) || !target[0] || wcschr(target, L'"')) return fail("the note that says where this command is makes no sense.");
    if (GetFileAttributesW(target) == INVALID_FILE_ATTRIBUTES) return fail("this command isn't there right now. Is it being updated, or on a drive that isn't connected?");

    const wchar_t *rest = words(GetCommandLineW());
    if (lstrlenW(target) + lstrlenW(rest) + 3 >= LONG) return fail("these are more words than Windows passes on.");
    line[0] = L'"';
    lstrcpyW(line + 1, target);
    lstrcatW(line, L"\"");
    lstrcatW(line, rest);

    /* If this one is ended, so is the tool. */
    HANDLE job = CreateJobObjectW(NULL, NULL);
    JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits = { 0 };
    limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | JOB_OBJECT_LIMIT_SILENT_BREAKAWAY_OK;
    if (job) SetInformationJobObject(job, JobObjectExtendedLimitInformation, &limits, sizeof limits);

    STARTUPINFOW start = { sizeof start };
    PROCESS_INFORMATION tool;
    GetStartupInfoW(&start);
    start.lpReserved = NULL;
    SetConsoleCtrlHandler(ignore, TRUE);
    if (!CreateProcessW(target, line, NULL, NULL, TRUE, CREATE_SUSPENDED, NULL, NULL, &start, &tool)) {
        DWORD why = GetLastError();
        if (why == ERROR_ELEVATION_REQUIRED) return fail("this command wants to be started by an administrator.");
        fprintf(stderr, "SourceBK: this command couldn't be started (Windows says %lu).\n", why);
        return 126;
    }
    if (job) AssignProcessToJobObject(job, tool.hProcess);
    ResumeThread(tool.hThread);
    CloseHandle(tool.hThread);
    WaitForSingleObject(tool.hProcess, INFINITE);
    DWORD code = 1;
    GetExitCodeProcess(tool.hProcess, &code);
    return (int)code;
}
