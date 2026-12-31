@rem The same as Yarn's own, but without looking at NUL, which nothing in the sandbox may open.
@node "%~dp0yarn.js" %*
