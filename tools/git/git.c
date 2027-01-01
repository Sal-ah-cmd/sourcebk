// Stands in for git while a program is built in Windows' sandbox, where the real one can't start.
// Many projects ask git for their own version. SourceBK knows it, because it fetched the source, and passes it along in
// SOURCEBK_TAG and SOURCEBK_COMMIT. This answers the usual questions from those and refuses everything else.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static int has(int count, char** words, const char* what) {
  for (int i = 1; i < count; i++) if (strncmp(words[i], what, strlen(what)) == 0) return i;
  return 0;
}

int main(int count, char** words) {
  const char *tag = getenv("SOURCEBK_TAG"), *commit = getenv("SOURCEBK_COMMIT");
  int at = 1;
  while (at < count && words[at][0] == '-') { // Options before the question, such as "-C folder".
    if (strcmp(words[at], "--version") == 0) { puts("git version 2.56.1"); return 0; }
    at += strcmp(words[at], "-C") == 0 || strcmp(words[at], "-c") == 0 || strcmp(words[at], "--git-dir") == 0 || strcmp(words[at], "--work-tree") == 0 ? 2 : 1;
  }
  const char* ask = at < count ? words[at] : "";
  if (!tag || !commit || strlen(commit) < 12) { fputs("fatal: not a git repository\n", stderr); return 128; }
  if (strcmp(ask, "describe") == 0) {
    if (has(count, words, "--long")) printf("%s-0-g%.7s\n", tag, commit); else puts(tag);
    return 0;
  }
  if (strcmp(ask, "rev-parse") == 0) {
    int is = has(count, words, "--short");
    if (has(count, words, "--abbrev-ref")) puts("HEAD");
    else if (has(count, words, "--is-inside-work-tree")) puts("true");
    else if (has(count, words, "--git-dir")) puts(".git"); /* It isn't there, and those who ask only want to know when to look again. */
    else if (has(count, words, "--show") || has(count, words, "--git-")) return 128;
    else if (is) { int length = words[is][7] == '=' ? atoi(words[is] + 8) : 7; printf("%.*s\n", length < 4 || length > 40 ? 7 : length, commit); }
    else puts(commit);
    return 0;
  }
  if (strcmp(ask, "tag") == 0) { puts(tag); return 0; }
  // Nothing was changed and every part is there already.
  if (strcmp(ask, "status") == 0 || strcmp(ask, "diff") == 0 || strcmp(ask, "diff-index") == 0 || strcmp(ask, "submodule") == 0 || strcmp(ask, "update-index") == 0) return 0;
  fprintf(stderr, "fatal: SourceBK can't answer \"git %s\" while building\n", ask);
  return 128;
}
