# Builds the Methodology page (index.html) from template.html, and the build
# log (log.html) from log-template.html: the fonts and the pictures of the
# tool are put inside each page, so one file opens in any browser without
# the rest of the repository. Run it after changing the
# template or a picture:
#
#     python3 docs/almanac/build.py [a path for the page without the html wrapper]
#
# It needs Pillow (pip install pillow), to make the pictures small.

import base64, io, pathlib, re
from PIL import Image

here = pathlib.Path(__file__).resolve().parent
repo = here.parent.parent
art = repo / "unity/Assets/Playtester/Editor/Art"
icons = repo / "unity/Assets/Playtester/Resources/GameIcons/minidungeons"
fonts = repo / "unity/Assets/Playtester/Resources/VanguardFonts"

def b64(data):
    return base64.b64encode(data).decode()

def picture(path, size, kind="WEBP"):
    im = Image.open(path)
    im = im.convert("RGBA" if kind == "PNG" else "RGB")
    im = im.resize(size, Image.LANCZOS)
    out = io.BytesIO()
    if kind == "PNG":
        im.save(out, "PNG", optimize=True)
    else:
        im.save(out, "WEBP", quality=84)
    return b64(out.getvalue())

subs = {
    "FONT_STENCIL": b64((fonts / "BigShouldersStencil-Black.ttf").read_bytes()),
    "FONT_XB": b64((fonts / "BigShoulders-ExtraBold.ttf").read_bytes()),
    "FONT_B": b64((fonts / "BigShoulders-Bold.ttf").read_bytes()),
}
for name in ["scout", "agent-runner", "agent-killer", "agent-hunter", "agent-coward", "agent-regular"]:
    subs["IMG_" + name.upper().replace("-", "_")] = picture(art / (name + ".png"), (300, 360))
for name in ["chart-fight-scale", "chart-treasure-scale", "chart-coward-limit", "chart-treasure-measures",
             "chart-eval-levels", "chart-eval-players", "chart-eval-rolls", "chart-eval-apart"]:
    subs["CHART_" + name.upper().replace("-", "_")] = b64((art / (name + ".png")).read_bytes())
for name in ["hero", "monster", "treasure", "potion", "exit"]:
    subs["ICON_" + name.upper()] = picture(icons / (name + ".png"), (96, 96), "PNG")

def build(template, output, extra=None):
    page = (here / template).read_text()
    for key, value in subs.items():
        page = page.replace("{{" + key + "}}", value)
    left = re.findall(r"\{\{[A-Z_]+\}\}", page)
    assert not left, left
    # The page as a whole document, for the browser. (A copy without this
    # wrapper can be written with an output path, for a host that adds its own.)
    if extra:
        pathlib.Path(extra).write_text(page)
    doc = ('<!doctype html>\n<html lang="en">\n<head>\n<meta charset="utf-8">\n'
           '<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">\n'
           '</head>\n<body>\n' + page + '\n</body>\n</html>\n')
    (here / output).write_text(doc)
    print(output, len(doc) // 1024, "KB")

import sys
# The Methodology (template.html), and the build log (log-template.html): the
# decisions in the order the tool was built, linked from the Methodology.
build("template.html", "index.html", sys.argv[1] if len(sys.argv) > 1 else None)
build("log-template.html", "log.html")
