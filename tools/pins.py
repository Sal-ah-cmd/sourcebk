"""Looks up the newest .NET SDKs and Node.js, and prints their entries for tools.json.

Every download is checked against the fingerprint its maker publishes, then written down with our own kind (SHA-256).
Run it with the "Pins" workflow on GitHub.
"""
import hashlib
import json
import urllib.request

DOTNET = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/"
NODE = "https://nodejs.org/dist/"


def get(url):
    with urllib.request.urlopen(url, timeout=300) as answer:
        return answer.read()


def portable(url, published, kind, bin, exe):
    data = get(url)
    if hashlib.new(kind, data).hexdigest() != published.lower():
        raise SystemExit(f"{url} isn't what its maker published")
    return {"from": url, "sha256": hashlib.sha256(data).hexdigest(), "megabytes": round(len(data) / 2**20), "bin": bin, "exe": exe}


tools = {"dotnet": [], "node": []}
for channel in json.loads(get(DOTNET + "releases-index.json"))["releases-index"]:
    if channel["support-phase"] == "preview" or int(channel["channel-version"].split(".")[0]) < 8:  # Older projects still ask for older ones.
        continue
    sdk = json.loads(get(channel["releases.json"]))["releases"][0]["sdk"]
    files = {f["name"]: f for f in sdk["files"]}
    tools["dotnet"].append({"version": sdk["version"], "get": {
        system: portable(files[name]["url"], files[name]["hash"], "sha512", ".", exe)
        for system, name, exe in (("windows-x64", "dotnet-sdk-win-x64.zip", "dotnet.exe"), ("linux-x64", "dotnet-sdk-linux-x64.tar.gz", "dotnet"))}})

seen = set()
for release in json.loads(get(NODE + "index.json")):
    major = release["version"].split(".")[0]
    if not release["lts"] or major in seen or int(major[1:]) < 20:
        continue
    seen.add(major)
    version = release["version"]
    sums = {line.split()[1]: line.split()[0] for line in get(f"{NODE}{version}/SHASUMS256.txt").decode().splitlines()}
    tools["node"].append({"version": version[1:], "get": {
        system: portable(f"{NODE}{version}/{name}{ending}", sums[name + ending], "sha256", name + folder, exe)
        for system, name, ending, folder, exe in (
            ("windows-x64", f"node-{version}-win-x64", ".zip", "", "node.exe"),
            ("linux-x64", f"node-{version}-linux-x64", ".tar.gz", "/bin", "node"))}})
print("TOOLS " + json.dumps(tools))
