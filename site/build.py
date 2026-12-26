"""Builds the site into site/public. Needs Python with markdown, pygments and Pillow.

usage: build.py [folder with the downloads made by make_release.py]

Mods and guides are read from the Unity project beside this folder, so the site always shows what the project has.
Texts of the first page: pages/index.<language>.html. Version, addresses and YouTube videos: site.json.
"""
import html, json, os, re, shutil, subprocess, sys
import markdown
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.join(HERE, "..", "ZumbiBlocks")
PUBLIC = os.path.join(HERE, "public")
SITE = json.load(open(os.path.join(HERE, "site.json"), encoding="utf-8"))
RELEASE = os.path.join(HERE, "release.json")

WORDS = {
    "pt": dict(
        code="pt-BR", folder="", slogan="Reescrito do zero em C#, nos padrões atuais da Unity.", other="English",
        description="ZumbiBlocks reescrito do zero em C# na Unity 6.7 LTS. Jogo grátis para Windows e Linux, com servidores online, mods, editor de mapas e projeto aberto.",
        menu=[("index.html#inicio", "Início"), ("index.html#baixar", "Baixar"), ("index.html#mods", "Mods"),
              ("index.html#mapas", "Mapas"), ("index.html#projeto", "Projeto"), ("manual.html", "Manual")],
        head="Atirar na cabeça do zumbi", skip="Ir para o conteúdo", get="Baixar", search="Procurar no manual", none="Nada encontrado.",
        copy="Copiar", copied="Copiado", pdf="Baixar em PDF", lost="Os zumbis comeram esta página.", back="Voltar para o início",
        footer="Jogo original de <strong>AdrianKS</strong>. Atualizado por <strong>Acaso</strong>. Projeto de fã, não oficial e sem fins lucrativos.",
        links=[("https://zumbiblocks.yolasite.com/", "Site original de ZumbiBlocks"), ("https://store.steampowered.com/app/1941780/", "Zumbi Blocks 2 na Steam")],
        guides=dict(manual=("Modding.pt-BR.md", "Manual de mods", "ZumbiBlocks-Manual-de-mods.pdf"), servers=("OnlineServers.pt-BR.md", "Servidores pela internet", "ZumbiBlocks-Servidores.pdf")),
        files=dict(manual="manual.html", servers="servidores.html"),
        mods={
            "brute": "Um chefe novo a cada cinco hordas.",
            "container-port": "Um mapa de porto feito no editor.",
            "endless-hunt": "Os zumbis não param de chegar e sempre sabem onde você está.",
            "francais": "Coloca o francês no jogo.",
            "golden-ak47": "Muda só a aparência da AK-47.",
            "horde-night": "Sempre noite, com hordas maiores.",
            "katana": "Uma arma nova, com modelo próprio.",
            "laser-pistol": "Uma pistola nova, com som e cores próprios.",
        },
    ),
    "en": dict(
        code="en", folder="en", slogan="Rewritten from scratch in C#, on the current standards of Unity.", other="Português",
        description="ZumbiBlocks rewritten from scratch in C# with Unity 6.7 LTS. Free game for Windows and Linux, with online servers, mods, a map editor and an open project.",
        menu=[("index.html#inicio", "Home"), ("index.html#baixar", "Download"), ("index.html#mods", "Mods"),
              ("index.html#mapas", "Maps"), ("index.html#projeto", "Project"), ("manual.html", "Manual")],
        head="Shoot the head of the zombie", skip="Skip to the content", get="Download", search="Search the manual", none="Nothing found.",
        copy="Copy", copied="Copied", pdf="Download as PDF", lost="The zombies ate this page.", back="Back to the first page",
        footer="Original game by <strong>AdrianKS</strong>. Updated by <strong>Acaso</strong>. Unofficial, non-profit fan project.",
        links=[("https://zumbiblocks.yolasite.com/", "Original site of ZumbiBlocks"), ("https://store.steampowered.com/app/1941780/", "Zumbi Blocks 2 on Steam")],
        guides=dict(manual=("Modding.md", "Modding manual", "ZumbiBlocks-Modding-manual.pdf"), servers=("OnlineServers.md", "Servers on the internet", "ZumbiBlocks-Servers.pdf")),
        files=dict(manual="manual.html", servers="servers.html"),
        mods={
            "brute": "A new boss every five hordes.",
            "container-port": "A port map made with the editor.",
            "endless-hunt": "The zombies never stop coming and always know where you are.",
            "francais": "Adds French to the game.",
            "golden-ak47": "Changes only the look of the AK-47.",
            "horde-night": "Always night, with larger hordes.",
            "katana": "A new weapon with its own model.",
            "laser-pistol": "A new pistol with its own sound and colours.",
        },
    ),
}


def read(*path): return open(os.path.join(HERE, *path), encoding="utf-8-sig").read()
def esc(text): return html.escape(str(text), quote=True)
def size(count, language):
    text = f"{count / 1e6:.0f} MB" if count >= 1e7 else f"{count / 1e6:.1f} MB" if count >= 1e6 else f"{max(1, round(count / 1e3))} KB"
    return text.replace(".", ",") if language == "pt" else text


def write(path, text):
    full = os.path.join(PUBLIC, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full, "w", encoding="utf-8", newline="\n") as file: file.write(text)


def page(language, name, title, body, kind, root):
    """The frame that every page shares: header, menu and footer."""
    w = WORDS[language]
    other = "en" if language == "pt" else "pt"
    twin = next((WORDS[other]["files"][k] for k, f in w["files"].items() if f == name), name)
    there = root + (WORDS[other]["folder"] + "/" if WORDS[other]["folder"] else "") + twin
    here = SITE["address"] + (w["folder"] + "/" if w["folder"] else "") + ("" if name == "index.html" else name)
    menu = "".join(f'<a href="{link.removeprefix("index.html") if name == "index.html" else link}"{" aria-current=page" if link == name else ""}>{text}</a>' for link, text in w["menu"])
    faces = "".join(f'<i style="background-image:url({root}img/face{i}.png)"></i>' for i in range(6))
    links = "".join(f'<br><a href="{link}">{text}</a>' for link, text in w["links"])
    return f"""<!DOCTYPE html>
<html lang="{w['code']}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{esc(title)}</title>
<meta name="description" content="{esc(w['description'])}">
<link rel="canonical" href="{here}">
<meta property="og:type" content="website"><meta property="og:title" content="{esc(title)}"><meta property="og:description" content="{esc(w['description'])}">
<meta property="og:url" content="{here}"><meta property="og:image" content="{SITE['address']}img/share.jpg"><meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#8b0000">
<link rel="icon" href="{root}img/icon.png">
<link rel="stylesheet" href="{root}assets/style.css">
<script src="{root}assets/site.js" defer></script>
</head>
<body class="{kind}">
<a class="skip" href="#content">{w['skip']}</a>
<header class="top"><canvas aria-hidden="true"></canvas><div class="wrap">
<button class="head" aria-label="{w['head']}"><span class="cube">{faces}</span></button>
<div><p class="name"><a href="index.html">ZumbiBlocks</a></p><p class="slogan">{w['slogan'] if kind != 'docs' else title.split(' - ')[0]}</p></div>
</div></header>
<nav class="menu"><div class="wrap">{menu}<a class="lang" lang="{WORDS[other]['code']}" href="{there}">{w['other']}</a></div></nav>
<div id="content">
{body}
</div>
<footer><div class="wrap"><p>{w['footer']}</p><p><a href="{SITE['repository']}">GitHub</a>{links}</p></div></footer>
</body>
</html>
"""


def fill(text, values):
    """Replaces {{name}} and {{name:key}}. A name that does not exist stops the build."""
    def value(match):
        found = values[match[1]]
        return str(found(match[2]) if match[2] else found)
    return re.sub(r"\{\{(\w+)(?::([\w-]+))?\}\}", value, text)


def first_page(language, release):
    w, root = WORDS[language], "../" if WORDS[language]["folder"] else ""
    examples = os.path.join(PROJECT, "ModExamples")
    cards = ""
    for mod in sorted(os.listdir(examples)):
        manifest = json.loads(open(os.path.join(examples, mod, "mod.json"), encoding="utf-8-sig").read())
        about = w["mods"].get(mod, manifest["description"])
        entry = release["mod:" + mod]
        cards += (f'<article class="mod"><img src="{root}img/mods/{mod}.png" alt="" loading="lazy" width="84" height="84"><div><h3>{esc(manifest["name"])}</h3><p>{esc(about)}</p>'
                  f'<a href="{root}downloads/{entry["file"]}" download>{w["get"]}</a> <span class="tag">{manifest["version"]}, {size(entry["bytes"], language)}</span></div></article>')

    def url(kind): return root + "downloads/" + release[kind]["file"] if kind.startswith("mod:") else f'{SITE["repository"]}/releases/download/{SITE["release"]}/{release[kind]["file"]}'
    def loop(name):
        name += "" if name == "project" else "-" + language
        return f'<video data-loop="{root}video/{name}.mp4" poster="{root}video/{name}.jpg" muted loop playsinline preload="none" width="960" height="540"></video>'
    video = SITE["youtube"][language]
    trailer = (f'<iframe src="https://www.youtube-nocookie.com/embed/{video}" title="Trailer" allow="fullscreen; picture-in-picture" allowfullscreen></iframe>' if video else
               f'<video controls preload="none" poster="{root}video/trailer-{language}.jpg" src="{root}video/trailer-{language}.mp4"></video>')
    guide = lambda key: os.path.join(PUBLIC, "downloads", w["guides"][key][2])
    body = fill(read("pages", f"index.{language}.html"), dict(
        version=SITE["version"], unity=SITE["unity"], repository=SITE["repository"], trailer=trailer, loop=loop, mods=cards, url=url,
        size=lambda kind: size(release[kind]["bytes"], language),
        pdf=lambda key: f'{root}downloads/{w["guides"][key][2]}', pdfsize=lambda key: size(os.path.getsize(guide(key)), language) if os.path.exists(guide(key)) else "PDF"))
    return page(language, "index.html", "ZumbiBlocks - " + w["slogan"].split(",")[0], body, "home", root)


def anchor(text, _=None): return re.sub(r"[^\w\- ]", "", text.lower()).strip().replace(" ", "-")


def guide_page(language, key):
    """A guide of the project as a page, with its parts on the left and copy buttons on the code."""
    w, root = WORDS[language], "../" if WORDS[language]["folder"] else ""
    source, title, pdf = w["guides"][key]
    text = open(os.path.join(PROJECT, "Docs", source), encoding="utf-8-sig").read()
    text = re.sub(r"\A(# .+\n)\s*\*.+?\*\n", r"\1", text)             # link to the other language: the menu has it
    text = re.sub(r"(?m)^- \[[^\]]+\]\(#[^)]+\)\n", "", text)            # list of parts: the page makes its own
    for name, other in ((g[0], w["files"][k]) for k, g in w["guides"].items()): text = text.replace(f"]({name}", f"]({other}")
    made = markdown.Markdown(extensions=["tables", "fenced_code", "codehilite", "sane_lists", "toc"], extension_configs={"codehilite": {"guess_lang": False, "css_class": "code"}, "toc": {"slugify": anchor, "toc_depth": "2-3"}})
    body = made.convert(text)
    body = body.replace('<div class="code"><pre>', f'<div class="code"><button class="copy" data-done="{w["copied"]}">{w["copy"]}</button><pre>')
    body = body.replace("<table>", '<div class="scroll"><table>').replace("</table>", "</table></div>")
    names = {link for link in re.findall(r'id="([^"]+)"', body)}
    missing = [link for link in re.findall(r'href="#([^"]+)"', body) if link not in names]
    assert not missing, (source, missing)
    parts = lambda tokens: "<ul>" + "".join(f'<li><a href="#{t["id"]}">{t["name"]}</a>{parts(t["children"]) if t["children"] else ""}</li>' for t in tokens) + "</ul>"
    aside = (f'<aside class="toc"><input class="find" type="search" placeholder="{w["search"]}" aria-label="{w["search"]}" data-none="{w["none"]}"><div class="got" aria-live="polite"></div>'
             f'<nav>{parts(made.toc_tokens)}</nav><p style="margin-top:14px"><a class="btn" href="{root}downloads/{pdf}" download>{w["pdf"]}</a></p></aside>')
    return page(language, w["files"][key], f"{title} - ZumbiBlocks", f'<div class="wrap guide">{aside}<main class="text">{body}</main></div>', "docs", root)


def copy_files(downloads):
    for folder in ("assets", "video", "img"):
        shutil.rmtree(os.path.join(PUBLIC, folder), ignore_errors=True)
        if os.path.isdir(os.path.join(HERE, folder)): shutil.copytree(os.path.join(HERE, folder), os.path.join(PUBLIC, folder), dirs_exist_ok=True)
    icons = os.path.join(PROJECT, "Assets/ZumbiBlocks/UI/Icons")
    os.makedirs(os.path.join(PUBLIC, "img/mods"), exist_ok=True)
    for mod in os.listdir(os.path.join(PROJECT, "ModExamples")):
        shutil.copy(os.path.join(PROJECT, "ModExamples", mod, "preview.png"), os.path.join(PUBLIC, "img/mods", mod + ".png"))
    Image.open(os.path.join(icons, "UI_GameIcon.png")).convert("RGBA").resize((128, 128), Image.LANCZOS).save(os.path.join(PUBLIC, "img/icon.png"))
    if downloads:
        shutil.copy(os.path.join(downloads, "release.json"), RELEASE)
        shutil.rmtree(os.path.join(PUBLIC, "downloads", "mods"), ignore_errors=True)
        shutil.copytree(os.path.join(downloads, "mods"), os.path.join(PUBLIC, "downloads", "mods"))


def print_guides():
    """Prints each guide into a PDF with Chrome or Edge. Without them the PDFs of the last time stay."""
    places = [r"C:\Program Files\Google\Chrome\Application\chrome.exe", r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"]
    browser = next((p for p in places if os.path.exists(p)), shutil.which("google-chrome") or shutil.which("chromium"))
    if not browser: return print("no browser to print the guides")
    os.makedirs(os.path.join(PUBLIC, "downloads"), exist_ok=True)
    for w in WORDS.values():
        for key, (_, _, pdf) in w["guides"].items():
            source = "file:///" + os.path.abspath(os.path.join(PUBLIC, w["folder"], w["files"][key])).replace("\\", "/").replace(" ", "%20")
            subprocess.run([browser, "--headless", "--disable-gpu", "--no-pdf-header-footer", "--print-to-pdf=" + os.path.join(PUBLIC, "downloads", pdf), source], check=True, capture_output=True, timeout=60)


def check_links():
    """Every file that a page uses must exist."""
    for path, _, names in os.walk(PUBLIC):
        for name in (n for n in names if n.endswith(".html") and n != "404.html"):
            text = open(os.path.join(path, name), encoding="utf-8").read()
            for link in re.findall(r'(?:href|src|poster|data-loop)="([^"]+)"|url\(([^)]+)\)', text):
                link = (link[0] or link[1]).split("#")[0]
                if link and "://" not in link: assert os.path.exists(os.path.join(path, link)), f"{name}: {link}"


def main():
    downloads = sys.argv[1] if len(sys.argv) > 1 else None
    copy_files(downloads)
    release = json.load(open(RELEASE))
    for key in ("manual", "servers"):
        for language, w in WORDS.items(): write(os.path.join(w["folder"], w["files"][key]), guide_page(language, key))
    print_guides()
    for language, w in WORDS.items(): write(os.path.join(w["folder"], "index.html"), first_page(language, release))
    w = WORDS["pt"]
    lost = page("pt", "404.html", "404 - ZumbiBlocks", f'<main class="wrap"><section><h2>404</h2><p class="lead">{w["lost"]} {WORDS["en"]["lost"]}</p><p><a class="btn red" style="max-width:300px" href="index.html">{w["back"]}</a></p></section></main>', "home", "")
    base = "/" + SITE["address"].split("/", 3)[3]
    check_links()
    write("404.html", re.sub(r'(href|src)="(?!https?:|#)', rf'\1="{base}', lost).replace("url(img/", f"url({base}img/").replace(f'{base}404.html', f"{base}en/index.html"))   # shown at any address, so its links are complete
    write(".nojekyll", "")
    write("robots.txt", f"User-agent: *\nAllow: /\nSitemap: {SITE['address']}sitemap.xml\n")
    pages = [(w["folder"] + "/" if w["folder"] else "") + ("" if f == "index.html" else f) for w in WORDS.values() for f in ("index.html", *w["files"].values())]
    write("sitemap.xml", '<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n' + "".join(f"<url><loc>{SITE['address']}{p}</loc></url>\n" for p in pages) + "</urlset>\n")
    total = sum(os.path.getsize(os.path.join(p, n)) for p, _, names in os.walk(PUBLIC) for n in names)
    print(f"site ready, {total / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
