"""Turns the three Markdown files of this folder into Word files. Only the Markdown they use: headings, bold, lists and tables."""
import re
import zipfile
from pathlib import Path
from xml.sax.saxutils import escape

HERE = Path(__file__).parent
W = 'xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"'
TYPES = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
         '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
         '<Default Extension="xml" ContentType="application/xml"/>'
         '<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>')
RELS = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
        '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>')


def runs(text, size, bold=False):
    out = []
    for i, part in enumerate(re.split(r'\*\*', text)):
        if part:
            b = '<w:b/>' if bold or i % 2 else ''
            out.append(f'<w:r><w:rPr>{b}<w:sz w:val="{size}"/></w:rPr><w:t xml:space="preserve">{escape(part)}</w:t></w:r>')
    return ''.join(out)


def paragraph(text, size=20, bold=False, before=0, keep=False, page=False):
    props = f'<w:spacing w:before="{before}" w:after="80"/>' + ('<w:keepNext/>' if keep else '') + ('<w:pageBreakBefore/>' if page else '')
    return f'<w:p><w:pPr>{props}</w:pPr>{runs(text, size, bold)}</w:p>'


def table(rows):
    border = ''.join(f'<w:{s} w:val="single" w:sz="4" w:color="999999"/>' for s in ('top', 'left', 'bottom', 'right', 'insideH', 'insideV'))
    body = []
    for n, row in enumerate(rows):
        cells = ''.join(f'<w:tc><w:p>{runs(cell, 16, n == 0)}</w:p></w:tc>' for cell in row)
        body.append(f'<w:tr>{"<w:trPr><w:tblHeader/></w:trPr>" if n == 0 else ""}{cells}</w:tr>')
    grid = '<w:tblGrid>' + '<w:gridCol/>' * len(rows[0]) + '</w:tblGrid>'
    return f'<w:tbl><w:tblPr><w:tblW w:w="5000" w:type="pct"/><w:tblBorders>{border}</w:tblBorders></w:tblPr>{grid}{"".join(body)}</w:tbl><w:p/>'


def convert(name, landscape=False, one_per_page=False):
    blocks, rows = [], []
    for line in (HERE / f'{name}.md').read_text(encoding='utf-8').splitlines() + ['']:
        if line.startswith('|'):
            cells = [c.strip() for c in line.strip('|').split('|')]
            if not all(set(c) <= {'-'} and c for c in cells):
                rows.append(cells)
            continue
        if rows:
            blocks.append(table(rows))
            rows = []
        if line.startswith('# '):
            blocks.append(paragraph(line[2:], 32, True))
        elif line.startswith('## '):
            blocks.append(paragraph(line[3:], 26, True, 240, True, one_per_page))
        elif line.startswith('- '):
            blocks.append(paragraph('•  ' + line[2:]))
        elif line == '&nbsp;':
            blocks.extend(paragraph('') for _ in range(10))
        elif line:
            blocks.append(paragraph(line))
    width, height, orient = (16838, 11906, ' w:orient="landscape"') if landscape else (11906, 16838, '')
    section = (f'<w:sectPr><w:pgSz w:w="{width}" w:h="{height}"{orient}/>'
               '<w:pgMar w:top="1000" w:right="1000" w:bottom="1000" w:left="1000" w:header="500" w:footer="500" w:gutter="0"/></w:sectPr>')
    document = f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document {W}><w:body>{"".join(blocks)}{section}</w:body></w:document>'
    with zipfile.ZipFile(HERE / f'{name}.docx', 'w', zipfile.ZIP_DEFLATED) as docx:
        docx.writestr('[Content_Types].xml', TYPES)
        docx.writestr('_rels/.rels', RELS)
        docx.writestr('word/document.xml', document)


if __name__ == '__main__':
    convert('casos-breve')
    convert('casos', one_per_page=True)
    convert('respuestas-trazo')
    convert('hoja-valoracion', landscape=True)
