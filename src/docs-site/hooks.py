"""Makes the pages of the documentation site from the repository's README.

Every "## " section of the README becomes a page, and so does each "### " section named in
OWN_PAGE. The text before the first section, plus the Features section, is the home page.
Links between sections are pointed at the right page. A link to a section or a file that does
not exist stops the build.
"""

import re
from pathlib import Path

from mkdocs.exceptions import PluginError
from mkdocs.structure.files import File

ROOT = Path(__file__).resolve().parents[2]
README = ROOT / "README.md"

HOME_SECTION = "Features"      # shown on the home page
SKIPPED = {"Contents"}         # the site has its own navigation
OWN_PAGE = {"Memory gauge and alert"}  # "### " sections that get a page of their own

# Navigation groups. A section that is not named here goes into the last group, so a new
# README section is never lost.
USER_GUIDE = ["Install", "Use", "Memory gauge and alert", "Settings",
              "Where the app finds your login", "Privacy and security", "Rate limiting"]


def slug(heading):
    """The #anchor github.com gives a heading."""
    return re.sub(r"[^\w\- ]", "", heading.lower()).strip().replace(" ", "-")


def split(text):
    """Returns the text before the first section, and the sections as (heading, lines)."""
    intro, sections, parent, current = [], [], None, None
    fenced = False
    for line in text.splitlines():
        if line.startswith("```"):
            fenced = not fenced
        heading = None if fenced else re.match(r"(##|###) (.+)", line)
        if heading and heading[1] == "##":
            parent = current = []
            sections.append((heading[2], current))
        elif heading and heading[2] in OWN_PAGE:
            current = []
            sections.append((heading[2], current))
        elif heading:
            # Any other "### " belongs to the "## " above it, also after an OWN_PAGE section.
            current = parent
            current.append("## " + heading[2])
        else:
            (intro if current is None else current).append(line)
    return intro, sections


def pages():
    intro, sections = split(README.read_text(encoding="utf-8"))
    names = [heading for heading, _ in sections]
    for name in [HOME_SECTION, *OWN_PAGE, *USER_GUIDE]:
        if name not in names:
            raise PluginError(f"README.md has no section '{name}' (named in src/docs-site/hooks.py)")

    # Where each #anchor of the README is on the site.
    targets = {}
    for heading, lines in sections:
        if heading in SKIPPED:
            continue
        page = "index.md" if heading == HOME_SECTION else slug(heading) + ".md"
        targets[slug(heading)] = page + ("#" + slug(heading) if page == "index.md" else "")
        for line in lines:
            if line.startswith("## "):
                targets[slug(line[3:])] = f"{page}#{slug(line[3:])}"

    result = {}
    for heading, lines in sections:
        if heading == HOME_SECTION:
            links = " &middot; ".join(f"[{name}](#{slug(name)})" for name in USER_GUIDE[:4])
            start = "\n".join(intro)
            # The README's link to this site has no use on the site itself.
            start = re.sub(r"(?m)^\[Documentation site\].*\n\n?", "", start)
            # The links go above the badges, so they are in the first screen.
            start = start.replace("\n[![", f"\n[Source on GitHub](https://github.com/RetroCoreLabs/claude-ui) &middot; {links}\n\n[![", 1)
            result["index.md"] = convert(start + f"\n\n## {heading}\n" + "\n".join(lines), targets)
        elif heading not in SKIPPED:
            result[slug(heading) + ".md"] = convert(f"# {heading}\n" + "\n".join(lines), targets)
    return result, [name for name in names if name not in SKIPPED and name != HOME_SECTION]


def convert(text, targets):
    """GitHub Markdown to the Markdown of the site."""

    def link(match):
        target = match[1]
        if re.match(r"https?://", target):
            return match[0]
        if target.startswith("#"):
            if target[1:] not in targets:
                raise PluginError(f"README.md links to a section that does not exist: {target}")
            return f"]({targets[target[1:]]})"
        if not (ROOT / target).exists():
            raise PluginError(f"README.md links to a file that does not exist: {target}")
        return f"](https://github.com/RetroCoreLabs/claude-ui/blob/main/{target})"

    def image(match):
        # docs/ is the root of the site.
        source = match[1].removeprefix("docs/")
        return f"![{match[3]}]({source}){{ width={match[2]} }}"

    def note(match):
        body = re.sub(r"(?m)^> ?", "    ", match[2])
        return f"!!! {match[1].lower()}\n\n{body}"

    text = text.replace('<div align="center">', '<div align="center" markdown>')
    text = re.sub(r"\]\(([^)\s]+)\)", link, text)
    text = re.sub(r'<img src="([^"]+)" width="(\d+)" alt="([^"]+)">', image, text)
    text = re.sub(r"(?m)^> \[!(\w+)\]\n((?:>.*\n?)+)", note, text)
    return text


def on_config(config):
    _, names = pages()
    rest = [name for name in names if name not in USER_GUIDE]
    entry = lambda name: {name: slug(name) + ".md"}
    config.nav = [
        {"Home": "index.md"},
        {"User guide": [entry(name) for name in USER_GUIDE]},
        {"Project": [entry(name) for name in rest]},
    ]
    return config


def on_files(files, config):
    made, _ = pages()
    for uri, text in made.items():
        files.append(File.generated(config, uri, content=text))
    for name in ("assets/icon.svg", "assets/icon.png"):
        files.append(File.generated(config, name, abs_src_path=str(ROOT / name)))
    return files


def on_serve(server, config, builder):
    server.watch(str(README))
    return server
