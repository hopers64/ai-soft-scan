"""Проверяет PDF, созданные AI Soft Scan: структуру, страницы, встроенные изображения."""
from pathlib import Path
import sys
from pypdf import PdfReader
from PIL import Image
from io import BytesIO

sys.stdout.reconfigure(encoding="utf-8")
pdf_path = Path(sys.argv[1])
out_dir = pdf_path.parent / "extracted"
out_dir.mkdir(exist_ok=True)
reader = PdfReader(str(pdf_path), strict=True)
print(f"PDF: {pdf_path.name}; pages={len(reader.pages)}; encrypted={reader.is_encrypted}")
required = int(sys.argv[2]) if len(sys.argv) > 2 else len(reader.pages)
assert len(reader.pages) == required, (len(reader.pages), required)
meta = reader.metadata or {}
print("Title:", meta.get("/Title"), "| Author:", meta.get("/Author"), "| Producer:", meta.get("/Producer"))
for i, page in enumerate(reader.pages, 1):
    box = [float(x) for x in page.mediabox]
    width_pt, height_pt = box[2] - box[0], box[3] - box[1]
    xobjs = page["/Resources"]["/XObject"]
    for name, ref in xobjs.items():
        obj = ref.get_object()
        print(f"  page {i}: MediaBox={width_pt:.2f}x{height_pt:.2f} pt; image={obj['/Width']}x{obj['/Height']} {obj['/ColorSpace']} {obj.get('/Filter')} bytes={len(obj.get_data())}")
        assert abs(width_pt / height_pt - obj["/Width"] / obj["/Height"]) < 0.005
    images = list(page.images)
    assert len(images) == 1, len(images)
    raw = images[0].data
    im = Image.open(BytesIO(raw))
    im.load()
    print(f"           decoded {im.mode} {im.size}")
    ext = "png" if obj.get("/Filter") == "/FlateDecode" else "jpg"
    (out_dir / f"page-{i}.{ext}").write_bytes(raw)
print("PDF VALIDATION OK")
