from pypdf import PdfReader
import re, unicodedata
r=PdfReader('mapping-source.pdf')
rows=[]
for page in r.pages[67:]:
 for line in page.extract_text().splitlines():
  m=re.fullmatch(r'\s*([0-9A-F]{5});(\d{4})(?:;(\d{4}))?\s*',line)
  if not m: continue
  cp=int(m[1],16)
  for ref in [m[2],m[3]]:
   if not ref: continue
   index=int(ref); family=index//1000; pos=index%1000
   if family>3 or pos>255: continue
   rows.append((family,pos,cp,unicodedata.name(chr(cp),f'Unicode U+{cp:04X}').lower()))
rows.sort()
from pathlib import Path
Path('SymbolMappings.tsv').write_text('\n'.join(f'{a}\t{b}\t{c}\t{d}' for a,b,c,d in rows)+'\n',encoding='utf8')
print('Mappings:',len(rows), 'families', {i:sum(a==i for a,_,_,_ in rows) for i in range(4)})
print('Hearts:',[r for r in rows if 'heart' in r[3]][:12])
