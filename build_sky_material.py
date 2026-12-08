"""Build sky and pitch templates from the installed display material."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import struct
root=Path(__file__).resolve().parent
s=root/'pso-all'
def asset(name): 
    p,=s.rglob(name+'.uasset')
    return p
def get(h,p):return struct.unpack_from('<i',h,p)[0]
def put(h,p,v):struct.pack_into('<i',h,p,v)
def table(h):
    q=36+get(h,32);pos=get(h,q+8);items={}
    for _ in range(get(h,q+4)):
        length=get(h,pos);assert length>0
        items[h[pos+4:pos+3+length].decode()]=h[pos:pos+length+8]
        pos+=length+8
    assert pos==get(h,q+40)
    return items

def generate(material,package,texture,texture_path,archive):
    donor=asset('M_PSO_Adboard');dst=asset(material)
    h=donor.read_bytes();orig=dst.read_bytes();q=36+get(h,32);nq=36+get(orig,32)
    srcnames=table(h);dstnames=table(orig)
    alias={donor.stem:dst.stem,'/Game/3D/Soccer/Stadiums/-Materials/'+donor.stem:package+'/'+dst.stem,
           'PSO_Adboard':texture,'/Game/3D/Soccer/Stadiums/-Textures/PSO_Adboard':texture_path}
    entries=b''.join(dstnames[alias[k]] if k in alias else v for k,v in srcnames.items())
    data=bytearray(orig[:nq]+h[q:get(h,q+8)]+entries+h[get(h,q+40):]);delta=len(data)-len(h)
    put(data,28,len(data))
    for idx in (8,16,32,40,44,136,140,160,176):
        if get(h,q+idx)>0:put(data,nq+idx,get(h,q+idx)+(nq-q if idx==8 else delta))
    assert get(data,nq+28)==1
    struct.pack_into('<q',data,get(data,nq+32)+36,len(data))
    assert list(table(data))==[alias.get(k,k) for k in srcnames]
    with ZipFile(root/'editor'/archive,'w',ZIP_DEFLATED) as z:
        z.writestr(dst.relative_to(s).as_posix(),data)
        z.writestr(dst.with_suffix('.uexp').relative_to(s).as_posix(),donor.with_suffix('.uexp').read_bytes())

if __name__=='__main__':
    generate('M_Sky_Panning_Clouds2','/Engine/EngineSky','T_Sky_Blue','/Engine/EngineSky/T_Sky_Blue','sky-material.zip')
    generate('M_Grass','/Game/3D/Generic/Materials/Grass','T_Grass02','/Game/3D/Generic/Textures/Grass/T_Grass02','pitch-material.zip')
