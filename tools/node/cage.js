// Loaded into every Node.js that runs in a build, for two things that Windows doesn't let a program in a sandbox do, and one
// that Node.js itself doesn't do anymore.
//
// The first is opening "NUL", its name for nowhere. Node.js does that whenever a script starts another program and wants to
// ignore what it says, and then can't start that program at all. This gives it an empty file to read from, and one to
// write to, instead.
//
// The second is asking Windows for the real path of a file. Node.js can also work that out by itself, link by link.
//
// The third is MD4. Old versions of webpack number the pieces of a program with it, and Node.js has been without it since
// version 17. Any other sum does as well for that, so they get MD5. A build has nothing to protect with either.
'use strict';
const child = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');

let from, to;
const place = path.join(os.tmpdir(), `ignored-${process.pid}`);
const nowhere = i => i === 0 ? from ??= fs.openSync(place + '.in', 'a+') : to ??= fs.openSync(place + '.out', 'a');

function better(options) {
	if (!options || !options.stdio) return options;
	const stdio = options.stdio === 'ignore' ? ['ignore', 'ignore', 'ignore'] : options.stdio;
	return Array.isArray(stdio) ? { ...options, stdio: stdio.map((s, i) => s === 'ignore' && i < 3 ? nowhere(i) : s) } : options;
}

const spawn = child.ChildProcess.prototype.spawn;
child.ChildProcess.prototype.spawn = function (options) { return spawn.call(this, better(options)); };
for (const name of ['spawnSync', 'execFileSync', 'execSync']) {
	const real = child[name];
	child[name] = (...given) => real(...given.map(g => g && typeof g === 'object' && !Array.isArray(g) ? better(g) : g));
}

const real = fs.realpathSync, later = fs.realpath;
fs.realpathSync.native = (file, options) => real(file, options);
fs.realpath.native = (file, options, done) => later(file, options, done);
fs.promises.realpath = async (file, options) => real(file, options);
const crypto = require('crypto'), sum = crypto.createHash;
crypto.createHash = (name, ...more) => {
	try { return sum(name, ...more); }
	catch (problem) { if (String(name).toLowerCase() !== 'md4') throw problem; return sum('md5', ...more); }
};
require('module').syncBuiltinESMExports();
process.on('exit', () => {
	for (const [file, end] of [[from, '.in'], [to, '.out']]) if (file !== undefined) try { fs.closeSync(file); fs.unlinkSync(place + end); } catch { }
});
