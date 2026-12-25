"""Check the downloadable archive independently of the working site folder."""
from html.parser import HTMLParser
from pathlib import Path
from zipfile import ZipFile


class Links(HTMLParser):
    def __init__(self):
        super().__init__()
        self.buttons = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "a" and "data-download-app" in attrs:
            self.buttons.append((attrs.get("href"), attrs.get("download")))


with ZipFile("LockTFIn-Website.zip") as archive:
    expected = {"LockTFIn.png":"LockTFIn.png", "index.html": "website.html", "LockTFIn.ico": "LockTFIn.ico",
                "LockTFIn-Setup.exe": "LockTFIn-Setup.exe"}
    if sorted(archive.namelist()) != sorted(expected):
        raise ValueError("Unexpected website archive layout")
    for name, source in expected.items():
        if archive.read(name) != Path(source).read_bytes():
            raise ValueError(f"Stale or corrupt site file {name}")
    parser = Links()
    parser.feed(archive.read("index.html").decode("utf-8"))
    if parser.buttons != [("./LockTFIn-Setup.exe", "LockTFIn-Setup.exe")]*3:
        raise ValueError("A download link does not point to the packaged installer")
    print("PASS all three download links and archived site files")

