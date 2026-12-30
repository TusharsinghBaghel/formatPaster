"""Optional independent display probe with LibreOffice and Poppler. Run from source root."""
from pathlib import Path
from tempfile import TemporaryDirectory
import argparse
import re
import shutil
import subprocess

from interop import cli, import_file, read_sheet

def convert(directory, target, *files):
    result = subprocess.run([
        "soffice", "-env:UserInstallation=" + (directory/"profile").as_uri(),
        "--headless", "--norestore", "--nodefault", "--nofirststartwizard",
        "--convert-to", target, "--outdir", str(directory),
        *(str(directory/f) for f in files)
    ], check=True, capture_output=True, timeout=180, text=True)
    if result.stderr:
        print(result.stderr.strip())

def render(directory, output):
    raw = cli("Word", Path("sample.md").read_text(encoding="utf-8"))
    a, z, b, y = map(int, re.findall(rb"(?m)^\w+:(\d{10})\r", raw)[:4])
    assert a < b < y < z == len(raw)
    (directory/"sample.html").write_bytes(raw[a:z])
    values = [
        ["ID", "Expression", "Signed", "Amount"],
        ["00071", "=1+1", "-25.00", "+00.50"],
        ["00072", "=2+3", "-0.00", "001.00"],
        ["00100", "=A1", "1E03", "3/4"]
    ]
    source = "\n".join("\t".join(r) for r in values)
    (directory/"exact.xml").write_bytes(cli("Excel", source, "--xml"))
    # No forced input filter here. Verify XML auto-detection separately from interop.py.
    convert(directory, "fods", "exact.xml")
    assert read_sheet(directory/"exact.fods") == values, "Calc did not preserve the 4 by 4 matrix"
    import_file(directory, "HTML (StarWriter)", "docx:Office Open XML Text", "sample.html")
    convert(directory, "pdf", "sample.docx", "exact.fods")
    for name in ["exact", "sample"]:
        file = directory/(name + ".pdf")
        text = subprocess.check_output(["pdftotext", "-layout", str(file), "-"], encoding="utf-8")
        if name == "exact":
            lines = [line.split() for line in text.splitlines()]
            assert all(row in lines for row in values), "Inspect Calc PDF for clipped or altered cells"
        else:
            assert all(token in text for token in ("Delivery notes", "Orders", "00071", "Green tea", "=1+1", "Café", "Maya", "010"))
        subprocess.run(["pdftoppm", "-singlefile", "-scale-to", "1050", "-png", str(file), str(directory/name)], check=True, timeout=60)
    # Publish only renders. Leave the isolated profile and intermediate files in temporary storage.
    output.mkdir(parents=True, exist_ok=False)
    for name in ("exact.pdf", "sample.pdf", "exact.png", "sample.png"):
        shutil.copyfile(directory/name, output/name)
    print("XML autodetection, 4×4 string readback, all displayed values and Writer sentinels passed.")
    print("Inspect both PNGs visually in", output)

if __name__ == "__main__":
    if not __debug__:
        raise RuntimeError("Use Python with assertions enabled")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("new_folder", type=Path, help="New local folder for the two synthetic PDF and PNG pairs")
    args = parser.parse_args()
    if args.new_folder.exists():
        parser.error("Choose a new destination to avoid overwriting prior evidence")
    with TemporaryDirectory() as tmp:
        render(Path(tmp).absolute(), args.new_folder)
