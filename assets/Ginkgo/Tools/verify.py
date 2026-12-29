"""Offline validation. Run with Blender 4.3 --background --factory-startup --disable-autoexec --python-exit-code 1 -P Tools/verify.py"""
import bpy, json, numpy as np, struct, sys
from pathlib import Path
from io_scene_fbx import parse_fbx
ROOT=Path(__file__).resolve().parents[1]
def inspect_fbx(p):
    header,version=parse_fbx.parse(str(p))
    def elem(node,key):
        return next(t for t in node.elems if t.id==key)
    def props(node):
        return {a.props[0]:a.props[4:] for a in elem(node,b'Properties70').elems if a.id==b'P'}
    settings=props(elem(header,b'GlobalSettings'))
    items=elem(header,b'Objects')
    node=props(elem(items,b'Model'))
    vertex=np.array(elem(elem(items,b'Geometry'),b'Vertices').props[0]).reshape(-1,3)
    assert version==7500 and settings[b'UnitScaleFactor'][0]==1 and settings[b'UpAxis'][0]==1
    assert np.allclose(node.get(b'Lcl Scaling',[1,1,1]),1)
    assert np.allclose(node.get(b'Lcl Rotation',[0,0,0]),0,atol=0.0001)
    assert abs(np.ptp(vertex[:,1]) - 1300) < .01
    return {'file_version':version,'centimeters_per_unit':1,'y_up':True,'raw_size_cm_xyz':np.ptp(vertex,0).round(4).tolist()}
def check_materials(p):
    assert {f.name for f in p.parent.iterdir() if not f.name.startswith('.')}=={p.name}|{p.stem+'_'+k+'.png' for k in ('BaseColor','Normal','ControlMask','MaskMap')}
    for k in ('BaseColor','Normal','ControlMask','MaskMap'):
        file=p.with_name(p.stem+'_'+k+'.png')
        hdr=file.read_bytes()[:26]
        assert hdr[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',hdr[16:24])==(1024,1024)
        assert hdr[24:26]==bytes([8,2 if k=='Normal' else 6])
        img=bpy.data.images.load(str(file))
        img.alpha_mode='CHANNEL_PACKED'
        img.colorspace_settings.name='Non-Color'
        texels=np.empty(1024*1024*4,dtype=np.float32)
        img.pixels.foreach_get(texels)
        px=texels.reshape(-1,4)
        if k=='BaseColor':
            assert (px[:,3]<.01).sum()>120000 and (px[:,3]>.99).sum()>350000
        elif k=='Normal':
            assert px[:,2].min()>.45 and px[:,0].std()>.01
        elif k=='MaskMap':
            assert px[:,:3].max()==0 and .15<px[:,3].min()<px[:,3].max()<.5
        else:
            assert px.max()==0
def inspect_glb(path):
    with path.open('rb') as file:
        header,version,size,length,kind=struct.unpack('<4sIII4s',file.read(20))
        j=json.loads(file.read(length))
        assert header==b'glTF' and version==2 and kind==b'JSON' and path.stat().st_size==size
        assert len(j['materials'])==1 and len(j['meshes'])==1 and len(j['meshes'][0]['primitives'])==1
        m=j['materials'][0]
        assert m['doubleSided'] and m['alphaMode']=='MASK' and m['alphaCutoff']==.5
        assert len(j['images'])==2 and all('bufferView' in i for i in j['images'])
        assert 'uri' not in j['buffers'][0]
        bin_size,chunk_type=struct.unpack('<I4s',file.read(8))
        assert chunk_type==b'BIN\x00'
        data=file.read(bin_size)
        images={t['name']:j['bufferViews'][t['bufferView']] for t in j['images']}
        for suffix in ('Normal','BaseColor'):
            name=path.stem+'_'+suffix
            buf=images[name]
            start=buf.get('byteOffset',0)
            assert data[start:start+buf['byteLength']]==(ROOT/'Import'/path.stem/(name+'.png')).read_bytes()
def check(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    result={}
    if path.suffix=='.fbx':
        result.update(inspect_fbx(path))
        bpy.ops.import_scene.fbx(filepath=str(path),use_image_search=False,bake_space_transform=True)
        check_materials(path)
    else:
        inspect_glb(path)
        bpy.ops.import_scene.gltf(filepath=str(path))
    objects=list(bpy.context.scene.objects)
    assert len(objects)==1 and objects[0].type=='MESH'
    ob=objects[0]
    assert ob.name==path.stem
    m=ob.data
    assert len(m.materials)==1 and m.materials[0].name==path.stem and len(m.uv_layers)==1
    assert np.allclose(ob.scale[:],1) and np.allclose(ob.location[:],0)
    assert ob.matrix_world.to_3x3().determinant()>0
    vs=np.array([ob.matrix_world@v.co for v in m.vertices])
    assert np.isfinite(vs).all() and abs(vs[:,2].min())<.001
    assert np.linalg.norm(vs[vs[:,2]<.08,:2].mean(0))<.12
    assert all(len(t.vertices)==3 and t.area>1e-10 for t in m.polygons)
    assert len({tuple(sorted(t.vertices)) for t in m.polygons})==len(m.polygons)
    uv=np.array([tuple(d.uv) for d in m.uv_layers[0].data]).reshape((-1,3,2))
    assert np.isfinite(uv).all() and uv.min()>=0 and uv.max()<=1
    a,b=(uv[:,1]-uv[:,0]),(uv[:,2]-uv[:,0])
    assert np.min(np.abs(a[:,0]*b[:,1]-a[:,1]*b[:,0]))>1e-12
    normals=np.array([c.vector[:] for c in m.corner_normals])
    assert np.isfinite(normals).all() and np.min(np.linalg.norm(normals,axis=1))>.98
    count=len(m.polygons)
    result.update(name=ob.name,triangles=count,vertices=len(vs),dimensions_m_whd=np.ptp(vs,0)[[0,2,1]].round(5).tolist(),base_z_m=round(float(vs[:,2].min()),5),meshes=1,materials=1,uv_layers=1,degenerate_triangles=0)
    print('PASS',path.name,result)
    triangles=np.array([tuple(t.vertices) for t in m.polygons])
    return result,vs,vs[triangles],uv
report={'application':'Blender '+bpy.app.version_string,'game_editor':'untested','assets':{}}
for tag in ['GinkgoLite', 'GinkgoGold']:
    fbx,p,fp,fu=check(ROOT/'Import'/tag/(tag+'.fbx'))
    glb,q,gp,gu=check(ROOT/'Models'/(tag+'.glb'))
    assert np.allclose(fbx['dimensions_m_whd'],[10.6, 13.0, 10.0],atol=1e-4)
    assert np.allclose(fbx['dimensions_m_whd'],glb['dimensions_m_whd'],atol=.0001)
    assert np.allclose(p.min(0),q.min(0),atol=1e-4) and np.allclose(p.max(0),q.max(0),atol=1e-4)
    assert glb['triangles']<fbx['triangles']<(9000 if tag.endswith('Lite') else 18000)
    # FBX keeps the order of the generated triangles and appends reversed cutouts.
    # Check world-space triangle centroids and UV centroids without depending on corner order.
    assert np.allclose(fp[:len(gp)].mean(1),gp.mean(1),atol=1e-4)
    assert np.allclose(fu[:len(gu)].mean(1),gu.mean(1),atol=1e-5)
    # Every appended back triangle must also occur in the visible part, reversed.
    first = len(gp)
    front = {tuple(v.round(5).flatten()) for v in np.concatenate((fp[:first],fu[:first]),axis=-1)}
    backs = {tuple(v[::-1].round(5).flatten()) for v in np.concatenate((fp[first:],fu[first:]),axis=-1)}
    assert len(backs)==len(fp)-first and backs.issubset(front)
    fbx['reversed_cutout_triangles']=len(backs)
    report['assets'][tag]={'fbx':fbx,'glb':glb}
if '--report' in sys.argv:
    file=Path(sys.argv[sys.argv.index('--report')+1])
    file.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
