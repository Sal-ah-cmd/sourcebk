# Turns a Python project into a program that runs without an installed Python. SourceBK's steps call it, one part at a time:
#
#   get     online:  the parts that build the project. Only finished packages, so nothing of them runs while it's online.
#   ask     offline: asks the project what else it takes to build it.
#   more    online:  and gets that.
#   wheel   offline: builds the project's own package with them.
#   parts   online:  everything that the package needs. Again only finished packages.
#   pack    offline: puts Python, those parts and a program file for each of its commands into one folder.
#
# With a list of exact versions in the project (uv, Poetry, PDM or a pinned requirements.txt), those versions are used.
import datetime
import glob
import os
import re
import shutil
import subprocess
import sys
import tomllib
import zipfile

what, build, out = sys.argv[1], sys.argv[2], sys.argv[3]
name = sys.argv[4] if len(sys.argv) > 4 else ''
backend, wheels, parts = (os.path.join(build, p) for p in ('backend', 'wheel', 'parts'))


def fail(text):
    print(text)
    sys.exit(1)


def plain(wanted, where):
    """Only names and versions. Anything else, such as a link or a folder, could make pip run something while it's online."""
    for one in wanted:
        if not re.fullmatch(r'[A-Za-z0-9][\w.-]*\s*(\[[\w\s,.-]*\])?\s*(\(?[<>=!~][^;@/\\]*)?\s*(;[^@/\\]*)?', one.strip()):
            fail(f'{where} asks for a part in a way that SourceBK doesn\'t allow: {one}')
    return [one.strip() for one in wanted]


def pip(*args, paths=()):
    env = dict(os.environ, PIP_DISABLE_PIP_VERSION_CHECK='1', PIP_NO_INPUT='1', PIP_NO_CACHE_DIR='1', PIP_NO_COLOR='1', PIP_PROGRESS_BAR='off')
    if paths:
        env['PYTHONPATH'] = os.pathsep.join(paths)
    return subprocess.run([sys.executable, '-P', '-m', 'pip', *args], env=env).returncode


def project():
    if not os.path.exists('pyproject.toml'):
        return {}
    with open('pyproject.toml', 'rb') as file:
        return tomllib.load(file)


def locked():
    """What the project's own list says: a file for pip with one exact version for each part, or nothing."""
    found = {}
    for name in ('uv.lock', 'poetry.lock', 'pdm.lock', 'pylock.toml'):
        if os.path.exists(name):
            with open(name, 'rb') as file:
                lock = tomllib.load(file)
            for one in lock.get('package', lock.get('packages', [])):
                if 'version' in one and one.get('source', {}).get('registry', 'x') and not {'editable', 'virtual', 'git', 'path', 'url', 'directory'} & set(one.get('source', {})):
                    found.setdefault(one['name'], set()).add(one['version'])
            break
    found = {name: versions.pop() for name, versions in found.items() if len(versions) == 1}  # Several mean that it depends on the system.
    if not found:
        return []
    file = os.path.join(build, 'versions.txt')
    with open(file, 'w', encoding='utf-8') as to:
        to.writelines(f'{name}=={version}\n' for name, version in sorted(found.items()))
    print(f'The project names the exact versions of {len(found)} parts')
    return ['-c', file]


def install(to, *args):
    """Only finished packages. Without the project's own list, none that came out in the last three days: a hijacked one is often found by then."""
    shutil.rmtree(to, True)
    versions = locked() if to == parts else []
    wait = [] if versions else ['--uploaded-prior-to', (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(days=3)).strftime('%Y-%m-%dT%H:%M:%SZ')]
    code = pip('install', '--only-binary', ':all:', '--no-compile', '--target', to, *versions, *wait, *args)
    if code:
        fail('Some of its parts can\'t be had as finished packages for this version of Python, or not in the versions it asks for.')


if what == 'get':
    os.makedirs(build, exist_ok=True)
    if name:  # Only a script, with nothing to build.
        sys.exit()
    needs = project().get('build-system', {}).get('requires', ['setuptools', 'wheel'])
    install(backend, *plain(needs, 'pyproject.toml'))

elif what == 'ask':
    # Some only say what else they need once they're asked, and for that a part of the project has to run.
    os.makedirs(build, exist_ok=True)
    more = []
    if not name:
        from pip._vendor.pyproject_hooks import BuildBackendHookCaller
        system = project().get('build-system', {})
        os.environ['PYTHONPATH'] = backend
        try:
            more = BuildBackendHookCaller('.', system.get('build-backend', 'setuptools.build_meta:__legacy__'), system.get('backend-path'), python_executable=sys.executable).get_requires_for_build_wheel()
        except Exception as problem:
            print(f'It didn\'t say what else it needs: {problem}')
    with open(os.path.join(build, 'more.txt'), 'w', encoding='utf-8') as file:
        file.write('\n'.join(more))

elif what == 'more':
    with open(os.path.join(build, 'more.txt'), encoding='utf-8') as file:
        more = plain([line for line in file.read().splitlines() if line.strip()], 'The project')
    if more:
        install(backend, *plain(project().get('build-system', {}).get('requires', ['setuptools', 'wheel']), 'pyproject.toml'), *more)

elif what == 'wheel':
    shutil.rmtree(wheels, True)
    os.makedirs(wheels)
    if name:
        sys.exit()
    # A package made from Git's history asks Git for its version. Here it gets the one that's being built.
    version = re.sub(r'^[^\d]*', '', os.environ.get('SOURCEBK_TAG', '')) or '0'
    if re.fullmatch(r'\d+(\.\d+)*((a|b|rc|\.post|\.dev)\d+)?', version):
        os.environ['SETUPTOOLS_SCM_PRETEND_VERSION'] = os.environ['PDM_BUILD_SCM_VERSION'] = os.environ['POETRY_DYNAMIC_VERSIONING_BYPASS'] = version
    if pip('wheel', '--no-deps', '--no-build-isolation', '--no-index', '--wheel-dir', wheels, '.', paths=[backend]):
        fail('The project\'s own package didn\'t build.')

elif what == 'parts':
    if name:
        needs = project().get('project', {}).get('dependencies', [])
        if os.path.exists('requirements.txt'):
            with open('requirements.txt', encoding='utf-8-sig') as file:
                needs = [re.sub(r'(^|\s)#.*', '', line).split(' --hash')[0].rstrip(' \\') for line in file]
        needs = plain([n for n in needs if n.strip() and not n.strip().startswith('--hash')], 'The project')
        if needs:
            install(parts, *needs)
        else:
            os.makedirs(parts, exist_ok=True)
    else:
        made = glob.glob(os.path.join(wheels, '*.whl'))
        for one in made:
            with zipfile.ZipFile(one) as zip:
                about = next(n for n in zip.namelist() if n.endswith('.dist-info/METADATA'))
                plain([line.split(':', 1)[1] for line in zip.read(about).decode().split('\n\n')[0].splitlines() if line.startswith('Requires-Dist:')], 'The project')
        install(parts, *made)

elif what == 'pack':
    shutil.rmtree(out, True)
    python = os.path.join(out, 'python')
    own = os.path.dirname(sys.executable)
    leave = {'test', 'idlelib', 'ensurepip', 'site-packages', '__pycache__', 'turtledemo', 'lib2to3'}
    shutil.copytree(own, python, ignore=lambda at, names: [n for n in names if n in leave or at == own and n.lower() in ('include', 'libs', 'scripts', 'share', 'program.py', 'python3.exe')])
    site = os.path.join(python, 'Lib', 'site-packages')
    shutil.copytree(parts, site, ignore=shutil.ignore_patterns('__pycache__', 'bin'))

    commands = []  # What each is called, whether it has windows, and what it starts.
    if name:
        app = os.path.join(out, 'app')
        shutil.copytree('.', app, ignore=shutil.ignore_patterns('.*', '__pycache__', 'tests', 'docs', 'venv'))
        with open(name, encoding='utf-8', errors='replace') as file:
            text = file.read()
        windows = re.search(r'^\s*(?:from|import)\s+(?:tkinter|customtkinter|PyQt\d|PySide\d|wx|kivy|pygame|dearpygui|flet|webview|ttkbootstrap|arcade|pyglet)\b', text, re.M)
        title = re.sub(r'[^\w .-]', '', sys.argv[5]) if len(sys.argv) > 5 else os.path.splitext(os.path.basename(name))[0]
        commands.append((title, bool(windows), f'import os, runpy, sys\napp = os.path.join(os.path.dirname(os.path.abspath(sys.argv[0])), "app")\nsys.path.insert(0, os.path.join(app, {os.path.dirname(name)!r}))\nos.chdir(app)\nsys.argv[0] = os.path.join(app, {name!r})\nrunpy.run_path(sys.argv[0], run_name="__main__")\n'))
    else:
        mine = {re.split('-', os.path.basename(w))[0].lower() for w in glob.glob(os.path.join(wheels, '*.whl'))}
        for folder in glob.glob(os.path.join(parts, '*.dist-info')):
            if os.path.basename(folder).split('-')[0].lower() not in mine:
                continue
            points, group = os.path.join(folder, 'entry_points.txt'), ''
            for line in open(points, encoding='utf-8') if os.path.exists(points) else []:
                line = line.strip()
                if line.startswith('['):
                    group = line.strip('[]')
                elif '=' in line and group in ('console_scripts', 'gui_scripts'):
                    called, to = (p.strip() for p in line.split('=', 1))
                    module, _, call = to.split('[')[0].strip().partition(':')
                    if re.fullmatch(r'[\w.-]+', called) and re.fullmatch(r'[\w.]+', module) and re.fullmatch(r'[\w.]*', call):
                        commands.append((called, group == 'gui_scripts', f'import sys\nfrom {module} import {call.split(".")[0]}\nsys.exit({call}())\n' if call else f'import runpy\nrunpy.run_module({module!r}, run_name="__main__")\n'))
            if not commands:
                for package in glob.glob(os.path.join(parts, '*', '__main__.py')):
                    called = os.path.basename(os.path.dirname(package))
                    if called.lower().replace('_', '') in {m.replace('_', '') for m in mine}:
                        commands.append((called, False, f'import runpy\nrunpy.run_module({called!r}, run_name="__main__")\n'))
    if not commands:
        fail('There\'s nothing in it that could be started. It may be a library for other programs.')

    # Small program files that come with pip: each starts the Python that's next to it, and not one that's installed.
    import pip._vendor.distlib as distlib
    for called, windows, text in commands:
        with open(os.path.join(os.path.dirname(distlib.__file__), 'w64.exe' if windows else 't64.exe'), 'rb') as file:
            start = file.read()
        kept = os.path.join(build, 'main.zip')
        with zipfile.ZipFile(kept, 'w') as zip:
            zip.writestr(zipfile.ZipInfo('__main__.py', (1980, 1, 1, 0, 0, 0)), text)
        with open(kept, 'rb') as file, open(os.path.join(out, called + '.exe'), 'wb') as to:
            to.write(start + f'#!<launcher_dir>\\python\\{"pythonw" if windows else "python"}.exe -E -s\r\n'.encode() + file.read())
    # Read once now, so that it starts faster and has no reason to write into its own folder later.
    import compileall
    compileall.compile_dir(out, quiet=2, workers=1, invalidation_mode=__import__('py_compile').PycInvalidationMode.UNCHECKED_HASH, stripdir=out)
    print('It can be started with ' + ', '.join(c for c, _, _ in commands))

else:
    fail(f'What is "{what}"?')
