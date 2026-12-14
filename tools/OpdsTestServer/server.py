import argparse
import base64
import io
import re
import time
import zipfile
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse
from xml.sax.saxutils import escape

from PIL import Image, ImageDraw, ImageFont

SERIES = [("Kilo Station", 6, (32, 74, 135)), ("Paper Moon", 4, (130, 40, 60)), ("Night Signal", 3, (40, 110, 70))]
PAGES = 12
PAGE_SIZE = 5
CACHE = {}


def font(size):
    try:
        return ImageFont.truetype("arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


def page(book, number):
    series, issue, colour = book["series"], book["number"], book["colour"]
    image = Image.new("RGB", (800, 1200), colour)
    draw = ImageDraw.Draw(image)
    draw.rectangle((40, 40, 760, 1160), outline=(255, 255, 255), width=6)
    draw.text((80, 120), series, fill=(255, 255, 255), font=font(80))
    draw.text((80, 230), f"Issue #{issue}", fill=(255, 255, 255), font=font(56))
    draw.text((400, 700), str(number + 1), fill=(255, 255, 255), font=font(300), anchor="mm")
    draw.text((80, 1080), "Paperbunkr test comic", fill=(255, 255, 255), font=font(40))
    out = io.BytesIO()
    image.save(out, "JPEG", quality=88)
    return out.getvalue()


def archive(book):
    if book["id"] not in CACHE:
        out = io.BytesIO()
        with zipfile.ZipFile(out, "w", zipfile.ZIP_STORED) as bundle:
            for number in range(PAGES):
                bundle.writestr(f"page{number + 1:03}.jpg", page(book, number))
            bundle.writestr(
                "ComicInfo.xml",
                f'<?xml version="1.0"?><ComicInfo><Series>{book["series"]}</Series><Number>{book["number"]}</Number>'
                f'<Year>2026</Year><PageCount>{PAGES}</PageCount></ComicInfo>',
            )
        CACHE[book["id"]] = out.getvalue()
    return CACHE[book["id"]]


def books():
    result = []
    for series, count, colour in SERIES:
        for number in range(1, count + 1):
            result.append({"id": f"{series.lower().replace(' ', '-')}-{number}", "series": series, "number": number, "colour": colour})
    return result


def feed(title, entries, next_href=None):
    next_link = f'<link rel="next" href="{next_href}" type="application/atom+xml;profile=opds-catalog"/>' if next_href else ""
    return (
        '<?xml version="1.0" encoding="utf-8"?>'
        '<feed xmlns="http://www.w3.org/2005/Atom" xmlns:dc="http://purl.org/dc/terms/" '
        'xmlns:calibre="http://calibre.kovidgoyal.net/2009/metadata" xmlns:pse="http://vaemendis.net/opds-pse/ns">'
        f"<id>urn:test:{escape(title)}</id><title>{escape(title)}</title><updated>2026-12-10T00:00:00Z</updated>"
        f'{next_link}{"".join(entries)}</feed>'
    )


def folder(title, href):
    return (
        f"<entry><id>urn:folder:{href}</id><title>{escape(title)}</title><updated>2026-12-10T00:00:00Z</updated>"
        f'<link rel="subsection" href="{href}" type="application/atom+xml;profile=opds-catalog"/></entry>'
    )


def title_of(book):
    stories = ["The Long Night", "Static", "Last Broadcast"]
    if book["series"] == "Night Signal":
        return stories[book["number"] - 1]
    return f"{book['series']} {book['number']}"


def comic(book):
    base = f"/opds/v1.2/books/{book['id']}"
    return (
        f"<entry><id>urn:test:{book['id']}</id><title>{escape(title_of(book))}</title>"
        f"<updated>2026-12-10T00:00:00Z</updated><author><name>Test Writer</name></author>"
        f"<summary>Made-up test comic, {PAGES} pages.</summary><dc:language>en</dc:language>"
        f'<calibre:series>{escape(book["series"])}</calibre:series><calibre:series_index>{book["number"]}</calibre:series_index>'
        f'<link rel="http://opds-spec.org/acquisition" href="{base}/file" type="application/vnd.comicbook+zip"/>'
        f'<link rel="http://vaemendis.net/opds-pse/stream" href="{base}/pages/{{pageNumber}}?zero_based=true" '
        f'type="image/jpeg" pse:count="{PAGES}"/></entry>'
    )


class Handler(BaseHTTPRequestHandler):
    def log_message(self, form, *args):
        print(time.strftime("%H:%M:%S"), form % args, self.headers.get("Range", ""), flush=True)

    def send(self, code, kind, body, extra=None, slow=False):
        self.send_response(code)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(body)))
        for key, value in (extra or {}).items():
            self.send_header(key, value)
        self.end_headers()
        if not slow:
            self.wfile.write(body)
            return
        for start in range(0, len(body), 16384):
            self.wfile.write(body[start : start + 16384])
            self.wfile.flush()
            time.sleep(16384 / (self.server.kbps * 1024))

    def authorised(self):
        if not self.server.user:
            return True
        expected = "Basic " + base64.b64encode(f"{self.server.user}:{self.server.password}".encode()).decode()
        return self.headers.get("Authorization") == expected

    def do_PATCH(self):
        body = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        print("progress", self.path, body.decode(), flush=True)
        self.send(204, "text/plain", b"")

    def do_GET(self):
        url = urlparse(self.path)
        if not self.authorised():
            self.send(401, "text/plain", b"Sign in", {"WWW-Authenticate": 'Basic realm="test"'})
            return
        try:
            self.route(url.path, parse_qs(url.query))
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError):
            print("client stopped the download", self.path, flush=True)

    def route(self, path, query):
        kind = "application/atom+xml;profile=opds-catalog"
        every = books()
        if path == "/opds":
            entries = [folder(name, f"/opds/series/{name.lower().replace(' ', '-')}") for name, _, _ in SERIES]
            entries.append(folder("All comics", "/opds/all"))
            self.send(200, kind, feed("Test library", entries).encode())
        elif path == "/opds/all":
            start = int(query.get("page", ["0"])[0])
            chunk = every[start * PAGE_SIZE : (start + 1) * PAGE_SIZE]
            more = f"/opds/all?page={start + 1}" if (start + 1) * PAGE_SIZE < len(every) else None
            self.send(200, kind, feed("All comics", [comic(b) for b in chunk], more).encode())
        elif match := re.fullmatch(r"/opds/series/([\w-]+)", path):
            chunk = [b for b in every if b["id"].rsplit("-", 1)[0] == match[1]]
            self.send(200, kind, feed(match[1], [comic(b) for b in chunk]).encode())
        elif match := re.fullmatch(r"/opds/v1\.2/books/([\w-]+)/file", path):
            self.send_file(next((b for b in every if b["id"] == match[1]), None))
        elif match := re.fullmatch(r"/opds/v1\.2/books/([\w-]+)/pages/(\d+)", path):
            book = next((b for b in every if b["id"] == match[1]), None)
            if book is None or int(match[2]) >= PAGES:
                self.send(404, "text/plain", b"No such page")
            else:
                self.send(200, "image/jpeg", page(book, int(match[2])))
        else:
            self.send(404, "text/plain", b"Not found")

    def send_file(self, book):
        if book is None:
            self.send(404, "text/plain", b"No such comic")
            return
        data = archive(book)
        match = re.fullmatch(r"bytes=(\d+)-", self.headers.get("Range", ""))
        start = int(match[1]) if match else 0
        if start >= len(data) and match:
            self.send(416, "text/plain", b"", {"Content-Range": f"bytes */{len(data)}"})
        elif match:
            extra = {"Content-Range": f"bytes {start}-{len(data) - 1}/{len(data)}"}
            self.send(206, "application/vnd.comicbook+zip", data[start:], extra, slow=bool(self.server.kbps))
        else:
            self.send(200, "application/vnd.comicbook+zip", data, slow=bool(self.server.kbps))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8099)
    parser.add_argument("--kbps", type=int, default=0)
    parser.add_argument("--user", default="")
    parser.add_argument("--password", default="")
    options = parser.parse_args()
    server = ThreadingHTTPServer(("127.0.0.1", options.port), Handler)
    server.kbps, server.user, server.password = options.kbps, options.user, options.password
    print(f"Test catalog at http://127.0.0.1:{options.port}/opds", flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
