"""Renders the package icon and the GitHub social preview with headless Chrome (macOS). Usage: python3 artwork/build.py"""
import subprocess, tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
PACKAGE_ICON = HERE.parent / "src/EFDoctor.Cli/Package/icon.png"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
TEAL, AMBER, WHITE = "#0F766E", "#FBBF24", "#FFFFFF"

def squiggle(x0, x1, y, amp, wave):
    """An editor squiggle as a smooth path that starts with a move."""
    d, x, up = f"M{x0},{y}", x0, True
    while x < x1 - 0.1:
        d += f" Q{x + wave / 4:.1f},{y - 2 * amp if up else y + 2 * amp} {x + wave / 2:.1f},{y}"
        x += wave / 2; up = not up
    return d

def line(d, color, width):
    return f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{width}" stroke-linecap="round" stroke-linejoin="round"/>'

def tile(bg, body):
    return f'<rect width="512" height="512" rx="112" fill="{bg}"/>{body}'

# "EF" as code the analyzer has flagged. Drawn as shapes, so it needs no font.
ICON = tile(TEAL,
        line("M222,118 H122 V318 H222 M122,218 H208", WHITE, 48) +
        line("M394,118 H298 V318 M298,218 H378", WHITE, 48) +
        line(squiggle(106, 406, 416, 24, 75), AMBER, 32))

def svg(body, size=None):
    dim = f' width="{size}" height="{size}"' if size else ""
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"{dim}>{body}</svg>'

def shot(html, out, w, h, transparent=False):
    with tempfile.TemporaryDirectory() as tmp:
        page = Path(tmp) / "page.html"; page.write_text(html)
        args = [CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                f"--user-data-dir={tmp}/profile", f"--window-size={w},{h}", f"--screenshot={out}"]
        if transparent: args.append("--default-background-color=00000000")
        subprocess.run(args + [page.as_uri()], check=True, capture_output=True, timeout=60)

CSS = """*{box-sizing:border-box;margin:0}body{width:1280px;height:640px;overflow:hidden;
font-family:-apple-system,'Segoe UI',sans-serif;position:relative}
.m{font-family:Menlo,Consolas,monospace}.k{color:#7CB7FF}.t{color:#5EEAD4}.f{color:#F2D58A}.c{color:#7D8FA0}
.sq{text-decoration:underline wavy #FBBF24;text-decoration-skip-ink:none}
.brand{display:flex;align-items:center;gap:20px;font-weight:700}"""
def page(style, body): return f"<!doctype html><meta charset=utf-8><style>{CSS}{style}</style><body>{body}"

CODE = """<span class=k>foreach</span> (<span class=k>var</span> order <span class=k>in</span> orders)
{
    order.Status = <span class=t>Status</span>.Shipped;
    <span class="sq">db.<span class=f>SaveChanges</span>()</span>;
}"""

SOCIAL = page("""body{background:#0B1B22;color:#fff;padding:64px 60px;display:flex;gap:48px;align-items:center}
 .l{width:500px}.brand{font-size:40px;margin-bottom:40px}h1{font-size:52px;line-height:1.12;letter-spacing:-1px;white-space:nowrap}
 p{font-size:27px;color:#A9BBC6;margin-top:26px;line-height:1.4}
 .w{flex:1;background:#12262F;border:1px solid #27404C;border-radius:16px;overflow:hidden}
 .tab{padding:15px 24px;font-size:19px;color:#A9BBC6;border-bottom:1px solid #27404C}
 pre{font-size:22px;line-height:1.7;padding:24px 24px 10px;color:#E6EEF2}.sq{text-decoration-thickness:3px;text-underline-offset:6px}
 .tip{margin:14px 24px 28px;padding:18px 20px;background:#0B1B22;border:1px solid #FBBF24;border-radius:10px;font-size:21px;line-height:1.45}
 .tip b{color:#FBBF24}""",
 f"""<div class=l><div class=brand>{svg(ICON,72)}EFDoctor</div><h1>EF Core bugs, <br>caught while<br>you type</h1>
 <p>Roslyn analyzers for your<br>IDE and your build.</p></div>
 <div class=w><div class="tab m">OrderService.cs</div><pre class=m>{CODE}</pre>
 <div class=tip><b class=m>EFD001</b>&emsp;SaveChanges executed inside a loop</div></div>""")

def main():
    (HERE / "icon.svg").write_text(svg(ICON) + "\n")
    shot(f"<style>*{{margin:0}}svg{{display:block}}</style>{svg(ICON, 512)}", PACKAGE_ICON, 512, 512, True)
    subprocess.run(["sips", "-z", "128", "128", str(PACKAGE_ICON)], check=True, capture_output=True)
    shot(SOCIAL, HERE / "social-preview.png", 1280, 640)

main()
