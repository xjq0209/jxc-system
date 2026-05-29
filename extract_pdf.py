import fitz, os

src = r'C:\Users\xjq\.openclaw\media\inbound\恒宇4月销售合同---43bb7dc6-f78a-44dc-9f10-2354e89a7c52.pdf'
out = r'C:\Users\xjq\Desktop\进销存'

doc = fitz.open(src)
print(f'页数: {doc.page_count}')

page = doc[0]
images = page.get_images(full=True)
print(f'内嵌图片: {len(images)}')

for i, img in enumerate(images):
    xref = img[0]
    base = doc.extract_image(xref)
    ext = base['ext']
    w, h = base['width'], base['height']
    fname = os.path.join(out, f'pdf_img_{i+1}.{ext}')
    with open(fname, 'wb') as f:
        f.write(base['image'])
    print(f'  [{ext}] {w}x{h} ({len(base["image"])/1024:.0f}KB) -> pdf_img_{i+1}.{ext}')

if len(images) == 0:
    print('PDF内没有内嵌图片')
    print('直接渲染页面...')
    pix = page.get_pixmap(dpi=200)
    pix.save(os.path.join(out, 'pdf_page.png'))
    print(f'  pdf_page.png ({pix.width}x{pix.height})')

doc.close()
