/*
 * Goes into the small programs that a Rust project runs while it's built: its build scripts and its macros. Nothing of it
 * gets into the finished program.
 *
 * Many of those ask Windows for the real path of a file and stop if there's no answer. In a sandbox there's none, because
 * Windows would have to look up what its drives are called, and a program in a sandbox may not. It does say which disk and
 * folder a file is in. SourceBK leaves a list of what those are called, and with that this gives the answer.
 */
#include <stddef.h>
typedef void *HANDLE;
typedef unsigned long DWORD;
typedef DWORD(__stdcall *Ask)(HANDLE, wchar_t *, DWORD, DWORD);

__declspec(dllimport) DWORD __stdcall GetLastError(void);
__declspec(dllimport) void __stdcall SetLastError(DWORD);
__declspec(dllimport) HANDLE __stdcall GetModuleHandleW(const wchar_t *);
__declspec(dllimport) void *__stdcall GetProcAddress(HANDLE, const char *);
__declspec(dllimport) DWORD __stdcall GetEnvironmentVariableW(const wchar_t *, wchar_t *, DWORD);

#define LONG 960 /* Both lists together are less than a page, so nothing has to be set up for them. */
#define DENIED 5

static DWORD __stdcall named(HANDLE file, wchar_t *to, DWORD room, DWORD how) {
    static const wchar_t start[] = L"\\\\?\\";
    wchar_t path[LONG], list[LONG];
    Ask windows = (Ask)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "GetFinalPathNameByHandleW");
    DWORD got = windows(file, to, room, how), length, i, j;
    if (got || GetLastError() != DENIED || (how & 7)) return got; /* 7: someone who asks for another kind of answer. */
    length = windows(file, path, LONG, how | 2);
    got = GetEnvironmentVariableW(L"SOURCEBK_DRIVES", list, LONG);
    SetLastError(DENIED);
    if (!length || length >= LONG || !got || got >= LONG) return 0;
    /* "B:=\Device\HarddiskVolume3\Users\...\work;C:=\Device\HarddiskVolume3", the longest first. */
    for (i = 0; list[i]; i = j + (list[j] == L';')) {
        DWORD from = i + 3, rest;
        for (j = from; list[j] && list[j] != L';'; j++) { }
        rest = j - from;
        if (rest > length || (path[rest] && path[rest] != L'\\')) continue;
        for (got = 0; got < rest && list[from + got] == path[got]; got++) { }
        if (got < rest) continue;
        got = 4 + 2 + (length > rest ? length - rest : 1);
        if (got + 1 > room) return got + 1;
        for (j = 0; j < 4; j++) to[j] = start[j];
        to[4] = list[i];
        to[5] = L':';
        to[6] = L'\\';
        for (j = 6; rest < length; j++, rest++) to[j] = path[rest];
        to[got] = 0;
        SetLastError(0);
        return got;
    }
    return 0;
}

/* Under the names that the linker looks for. It takes what's in a file like this one before it looks into a library. */
DWORD __stdcall GetFinalPathNameByHandleW(HANDLE file, wchar_t *to, DWORD room, DWORD how) { return named(file, to, room, how); }
Ask __imp_GetFinalPathNameByHandleW = named;
