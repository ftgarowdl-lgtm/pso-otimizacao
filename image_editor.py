"""Import an image into the validated texture layouts in the editor package."""
import io
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parent

def mips(data, bulk):
    fmt = re.search(rb'(PF_DXT1|PF_DXT5|PF_B8G8R8A8)\x00', data)
    if not fmt:
        raise ValueError('Formato de textura incompatível.')
    w, h, flags = struct.unpack_from('<III', data, fmt.start()-16)
    first, count = struct.unpack_from('<II', data, fmt.end())
    if flags != 1 or first or not 1 <= count <= 16:
        raise ValueError('Cabeçalho de textura incompatível.')
    mode = fmt[1][3:].decode()
    pos, bp = fmt.end()+8, 0
    for i in range(count):
        if struct.unpack_from('<I', data, pos)[0] != i:
            raise ValueError('Nível de textura inválido.')
        pos += 4
        size = w*h*4 if mode == 'B8G8R8A8' else ((w+3)//4)*((h+3)//4)*(8 if mode=='DXT1' else 16)
        if bp < len(bulk):
            if bp+size > len(bulk): raise ValueError('Bloco incompleto.')
            yield mode,w,h,bulk,bp,size
            bp += size
        else:
            yield mode,w,h,data,pos,size
            pos += size
        if struct.unpack_from('<III', data, pos) != (w,h,1):
            raise ValueError('Dimensões incompatíveis.')
        pos += 12
        w,h = max(1,w//2),max(1,h//2)
    if len(data)-pos != 16 or bp != len(bulk): raise ValueError('Tamanho incompatível.')

def face_patch(picture,w,h,buf,offset,size):
    from PIL import Image,ImageDraw,ImageFilter,ImageOps
    if w<32: return
    # Work on whole BC3 blocks around the face of the original UV atlas.
    bounds=(int(w*.365)//4*4,int(h*.145)//4*4,int(w*.587)//4*4,int(h*.393)//4*4)
    x,y,right,bottom=bounds
    width,height=right-x,bottom-y
    stride=((w+3)//4)*16
    rows=[offset+i*stride+(x//4)*16 for i in range(y//4,bottom//4)]
    rowbytes=width//4*16
    assert rows[-1]+rowbytes<=offset+size
    raw=b''.join(buf[start:start+rowbytes] for start in rows)
    skin=Image.frombytes('RGBA',(width,height),raw,'bcn',(3,'DXT5'))
    mask=Image.new('L',skin.size)
    ImageDraw.Draw(mask).ellipse((width*.05,height*.04,width*.95,height*.96),fill=255)
    mask=mask.filter(ImageFilter.GaussianBlur(max(1,width*.025)))
    overlay=ImageOps.fit(picture,skin.size,method=Image.Resampling.LANCZOS)
    alpha=skin.getchannel('A')
    skin.paste(overlay,(0,0),mask)
    skin.putalpha(alpha)
    output=io.BytesIO()
    skin.save(output,'DDS',pixel_format='DXT5')
    blocks=output.getvalue()[128:]
    assert len(blocks)==rowbytes*len(rows)
    for i,start in enumerate(rows): buf[start:start+rowbytes]=blocks[i*rowbytes:(i+1)*rowbytes]

def import_image(stem, path, dest, root=ROOT):
    from PIL import Image, ImageOps
    pitch = stem == 'pakchunk611-Imagem_P'
    if pitch:
        color = str(path)
        if not re.fullmatch(r'#[0-9a-fA-F]{6}', color):
            raise ValueError('Informe a cor no formato #RRGGBB.')
        picture = Image.new('RGBA', (4,4), color)
    else:
        with Image.open(path) as source:
            if source.format not in ('JPEG','PNG','WEBP','BMP') or source.width*source.height > 32_000_000:
                raise ValueError('Use PNG, JPG, BMP ou WebP com até 32 megapixels.')
            picture = ImageOps.exif_transpose(source).convert('RGBA')
    sky = stem == 'pakchunk601-Imagem_P'
    if sky and picture.width != 2*picture.height:
        # Lay out normal photos in angular space so one copy fits in a player's view.
        canvas = Image.new('RGB',(4096,2048))
        tile = ImageOps.pad(picture.convert('RGB'),(1024,1024),method=Image.Resampling.LANCZOS,
                            color=picture.convert('RGB').resize((1,1)).getpixel((0,0)))
        for y in range(0,2048,1024):
            for x in range(0,4096,1024):
                canvas.paste(tile,(x,y))
        picture = canvas.convert('RGBA')
    dest.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=dest.parent) as temp, ZipFile(root/'templates.zip') as templates:
        tmp=Path(temp)
        assets=tmp/'assets'
        if sky:
            with ZipFile(root/'sky-material.zip') as material:
                material.extractall(assets)
        if pitch:
            with ZipFile(root/'pitch-material.zip') as material:
                material.extractall(assets)
        files=json.loads(templates.read('index.json'))[stem]
        cache={}
        for base in files:
            target=assets/base
            target.parent.mkdir(parents=True,exist_ok=True)
            target.with_suffix('.uasset').write_bytes(templates.read(base+'.uasset'))
            data=bytearray(templates.read(base+'.uexp'))
            bulk=bytearray(templates.read(base+'.ubulk')) if base+'.ubulk' in templates.namelist() else bytearray()
            for fmt,w,h,buf,offset,size in mips(data,bulk):
                if stem=='pakchunk610-Imagem_P':
                    if fmt!='DXT5': raise ValueError('Formato da pele incompatível.')
                    face_patch(picture,w,h,buf,offset,size)
                    continue
                key=fmt,w,h
                if key not in cache:
                    img=picture.resize((w,h),Image.Resampling.LANCZOS)
                    if fmt=='B8G8R8A8':
                        payload=img.tobytes('raw','BGRA')
                    else:
                        f=io.BytesIO()
                        img.convert('RGB' if fmt=='DXT1' else 'RGBA').save(f,'DDS',pixel_format=fmt)
                        payload=f.getvalue()[128:]
                    if len(payload)!=size: raise ValueError('O codificador DDS requer uma versão recente do Pillow.')
                    cache[key]=payload
                buf[offset:offset+size]=cache[key]
            target.with_suffix('.uexp').write_bytes(data)
            if bulk: target.with_suffix('.ubulk').write_bytes(bulk)
        tool=root/('retoc.exe' if os.name=='nt' else 'retoc')
        if os.name!='nt' and not os.access(tool,os.X_OK): tool.chmod(tool.stat().st_mode | 0o100)
        toc=tmp/(stem+'.utoc')
        for args in [('to-zen','--version','UE5_4',assets,toc),('verify',toc)]:
            subprocess.run([tool,*args],check=True,capture_output=True)
        with ZipFile(tmp/'ready.zip','w',ZIP_DEFLATED) as archive:
            for ext in ('.pak','.ucas','.utoc'):
                p=toc.with_suffix(ext)
                archive.write(p,p.name)
        os.replace(tmp/'ready.zip',dest)

if __name__=='__main__':
    if sys.argv[1]=='--regions':
        from regions import report
        Path(sys.argv[2]).write_text(report(),encoding='utf8')
    else:
        import_image(sys.argv[1],Path(sys.argv[2]),Path(sys.argv[3]))
