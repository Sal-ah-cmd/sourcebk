#include <windows.h>
#include <shlobj.h>
#include <cstdio>
#pragma comment(lib, "shell32")
#pragma comment(lib, "ole32")
int main() {
  CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
  IShellFolder* desk = nullptr; HRESULT a = SHGetDesktopFolder(&desk); LPITEMIDLIST list = nullptr; HRESULT b = SHGetSpecialFolderLocation(nullptr, CSIDL_DESKTOP, &list);
  wchar_t text[MAX_PATH] = L""; HRESULT c = SHGetFolderPathW(nullptr, CSIDL_DESKTOP, nullptr, SHGFP_TYPE_CURRENT, text);
  HRESULT d = SHGetFolderPathW(nullptr, CSIDL_PERSONAL, nullptr, SHGFP_TYPE_CURRENT, text);
  printf("desktop folder %08lx, its place %08lx, its path %08lx, documents %08lx %ls\n", a, b, c, d, text); return 0;
}
