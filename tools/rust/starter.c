/*
 * Starts Rust's compiler for Cargo. For a build script or a macro, which run while the project is built, it adds "paths.obj"
 * to what goes into it. See there. Everything else is passed on as it is.
 */
#define WIN32_LEAN_AND_MEAN
#define UNICODE
#define _UNICODE
#include <windows.h>
#include <stdio.h>
#include <string.h>

#define LONG 32768

static wchar_t own[LONG], line[LONG];

static int fail(const char *what) {
    fprintf(stderr, "SourceBK: %s\n", what);
    return 127;
}

static wchar_t *after(wchar_t *all) {
    if (*all == L'"') {
        for (all++; *all && *all != L'"'; all++) { }
        if (*all) all++;
    }
    while (*all && *all != L' ' && *all != L'\t') all++;
    while (*all == L' ' || *all == L'\t') all++;
    return all;
}

int main(void) {
    wchar_t *words = after(GetCommandLineW()), *name;
    DWORD length = GetModuleFileNameW(NULL, own, LONG), code = 127;
    STARTUPINFOW info = { sizeof info };
    PROCESS_INFORMATION started;
    if (!*words) return fail("there's nothing to start.");
    if (!length || length >= LONG || !(name = wcsrchr(own, L'\\'))) return fail("its own folder isn't known.");
    lstrcpyW(name + 1, L"paths.obj");
    if (lstrlenW(words) + lstrlenW(own) + 32 >= LONG) return fail("these are more words than Windows passes on.");
    lstrcpyW(line, words);
    if (wcsstr(words, L"--crate-type proc-macro") || wcsstr(words, L"--crate-name build_script_")) {
        lstrcatW(line, L" -C \"link-arg=");
        lstrcatW(line, own);
        lstrcatW(line, L"\"");
    }
    if (!CreateProcessW(NULL, line, NULL, NULL, TRUE, 0, NULL, NULL, &info, &started)) return fail("Rust's compiler didn't start.");
    WaitForSingleObject(started.hProcess, INFINITE);
    GetExitCodeProcess(started.hProcess, &code);
    return (int)code;
}
