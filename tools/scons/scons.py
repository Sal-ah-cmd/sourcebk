"""Runs SCons with the compiler that SourceBK chose, also inside a sandbox.

SCons usually looks for compilers by itself. In a sandbox it can't: it may not ask Visual Studio's installer, nor run
its setup scripts, and MSYS2's own Python doesn't start in there. SourceBK has already found the compiler and set
everything up for it, so this only tells SCons what's there. Everything else is SCons as it comes.
"""
import os
import sys
import types


def microsoft(tools):
    """Visual Studio's compiler. Its environment is ours already."""
    import SCons.Tool.MSCommon.vc as vc

    # Tools 14.3x and 14.4x are both Visual Studio 2022, which SCons calls 14.3.
    minor = tools.split(".")[1][:1]
    version = "14." + ("3" if minor == "4" else minor)
    names = ("INCLUDE", "LIB", "LIBPATH", "PATH", "VC", "VS", "WINDOWS", "UCRT", "UNIVERSALCRT", "FRAMEWORK")
    settings = {name: value for name, value in os.environ.items() if name.upper().startswith(names) and name.upper() != "VCPKG_ROOT"}
    vc.get_installed_vcs = lambda env=None: [version]
    vc.msvc_find_valid_batch_script = lambda env, wanted: settings


def msys2():
    """Projects that build with MSYS2 look for a system called "msys" and expect GCC there."""
    import SCons.Platform
    import SCons.Platform.win32 as windows

    def generate(env):
        windows.generate(env)
        env["LIBPREFIX"] = "lib"
        env["LIBSUFFIX"] = ".a"
        env["OBJSUFFIX"] = ".o"
        env["LIBPREFIXES"] = ["$LIBPREFIX", ""]
        env["LIBSUFFIXES"] = ["$LIBSUFFIX", "$SHLIBSUFFIX"]

    msys = types.ModuleType("SCons.Platform.msys")
    msys.generate = generate
    sys.modules["SCons.Platform.msys"] = SCons.Platform.msys = msys
    SCons.Platform.platform_default = lambda: "msys"
    SCons.Platform.platform_module.__defaults__ = SCons.Platform.Platform.__defaults__ = ("msys",)


if __name__ == "__main__":
    if sys.platform == "win32":
        if os.environ.get("VCToolsVersion"):
            microsoft(os.environ["VCToolsVersion"])
        elif os.environ.get("MINGW_PREFIX"):
            msys2()
    import SCons.Script

    SCons.Script.main()
