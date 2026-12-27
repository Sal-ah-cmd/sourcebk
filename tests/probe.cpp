#include <windows.h>
#include <shlobj.h>
#include <dwrite.h>
#include <wincodec.h>
#include <cstdio>
#include <clocale>
#include <string>
#pragma comment(lib, "user32") 
#pragma comment(lib, "gdi32")
#pragma comment(lib, "shell32")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "advapi32")
#define SAY(...) (printf(__VA_ARGS__), printf("\n"), fflush(stdout))
static int monitors;
static BOOL CALLBACK Count(HMONITOR, HDC, LPRECT, LPARAM) { monitors++; return TRUE; }
int main() {
  SAY("locale %s", setlocale(LC_ALL, "en-US") ? "ok" : "none");
  SAY("com %08lx", CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED));
  HDC dc = GetDC(nullptr); SAY("screen dc %p error %lu", dc, GetLastError());
  wchar_t text[MAX_PATH] = L""; DWORD length = MAX_PATH; SetLastError(0);
  SAY("color profile %d error %lu", GetICMProfileW(dc, &length, text), GetLastError());
  SetLastError(0); SAY("monitors %d, %d error %lu", EnumDisplayMonitors(nullptr, nullptr, Count, 0), monitors, GetLastError());
  SAY("main monitor %p", MonitorFromWindow(nullptr, MONITOR_DEFAULTTOPRIMARY));
  IDWriteFactory* write = nullptr; HRESULT hr = DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)&write); SAY("dwrite %08lx", hr);
  if (write) { IDWriteFontCollection* fonts = nullptr; hr = write->GetSystemFontCollection(&fonts); SAY("fonts %08lx %u", hr, fonts ? fonts->GetFontFamilyCount() : 0); }
  IWICImagingFactory* wic = nullptr; SAY("wic %08lx", CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&wic)));
  for (int id : {CSIDL_FONTS, CSIDL_LOCAL_APPDATA, CSIDL_DESKTOP, CSIDL_APPDATA}) { text[0] = 0; hr = SHGetFolderPathW(nullptr, id, nullptr, SHGFP_TYPE_CURRENT, text); SAY("folder %d %08lx %ls", id, hr, text); }
  GetModuleFileNameW(nullptr, text, MAX_PATH); SAY("exe %ls", text);
  const wchar_t* data = _wgetenv(L"AppData"); SAY("AppData %ls", data ? data : L"none");
  if (data) { std::wstring f = std::wstring(data) + L"\\Aseprite"; SetLastError(0); BOOL made = CreateDirectoryW(f.c_str(), nullptr); SAY("make %ls: %d error %lu", f.c_str(), made, GetLastError()); FILE* o = _wfopen((f + L"\\x.ini").c_str(), L"wb"); SAY("write there: %s", o ? "ok" : "no"); if (o) fclose(o); }
  SetLastError(0); SAY("attributes of B:/ %lx error %lu, of B:/temp %lx error %lu", GetFileAttributesW(L"B:/"), GetLastError(), GetFileAttributesW(L"B:/temp"), GetLastError());
  WNDCLASSEXW type = { sizeof(type) }; type.lpfnWndProc = DefWindowProcW; type.hInstance = GetModuleHandleW(nullptr); type.lpszClassName = L"Probe";
  SetLastError(0); SAY("class %d error %lu", RegisterClassExW(&type), GetLastError());
  SetLastError(0); HWND w = CreateWindowExW(0, L"Probe", L"", WS_OVERLAPPEDWINDOW, 0, 0, 100, 100, nullptr, nullptr, type.hInstance, nullptr); SAY("window %p error %lu", w, GetLastError());
  SetLastError(0); HANDLE pipe = CreateFileW(L"NUL", GENERIC_READ, 3, nullptr, OPEN_EXISTING, 0, nullptr); SAY("nul %p error %lu", pipe, GetLastError());
  SAY("wintab %p error %lu", LoadLibraryW(L"wintab32.dll"), GetLastError());
  SetLastError(0); HANDLE con = GetStdHandle(STD_OUTPUT_HANDLE); SAY("stdout %p type %lu; attach console %d error %lu", con, GetFileType(con), AttachConsole(ATTACH_PARENT_PROCESS), GetLastError());
  SAY("done"); return 0;
}
