# Loaded into every Python that runs in a build, for two things that go wrong in Windows' sandbox.
#
# One is a folder that's only for the user, as "tempfile" and pip make them. Windows lets a program in a sandbox into a
# folder only if both the user and that sandbox may. So the program is locked out of the folder that it has just made.
# Everything in a build's own temporary folder is only for that build anyway.
#
# The other is opening "NUL", its name for nowhere. This gives it a file to write to instead.
import os
import sys

if sys.platform == 'win32':
    _mkdir = os.mkdir

    def mkdir(path, mode=0o777, *, dir_fd=None):
        return _mkdir(path, 0o777 if mode == 0o700 else mode, dir_fd=dir_fd)

    os.mkdir = mkdir
    if os.environ.get('TEMP'):
        try:
            _nowhere = os.path.join(os.environ['TEMP'], 'nowhere')
            open(_nowhere, 'a').close()
            os.devnull = _nowhere
        except OSError:
            pass
