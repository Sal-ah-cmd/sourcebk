"""Runs SCons the way it runs inside MSYS2, but with an ordinary Windows Python.

MSYS2's own Python can't start in a sandbox. Projects that build with MSYS2 look for a system called "msys" and expect
GCC there, so this answers to that name. Everything else is SCons as it comes.
"""
import sys
import types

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
    import SCons.Script

    SCons.Script.main()
