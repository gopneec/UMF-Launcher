import bpy,json,os
from mathutils import Vector
root=os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True)
out=[]
for slim in (False,True):
    group=bpy.data.collections.new("Slim" if slim else "Classic")
    bpy.context.scene.collection.children.link(group)
    arm=3 if slim else 4
    parts=[("Head",0,28,8,8,8,0,0,32,0),("Body",0,18,8,12,4,16,16,16,32),
           ("RightArm",-4-arm/2,18,arm,12,4,40,16,40,32),("LeftArm",4+arm/2,18,arm,12,4,32,48,48,48),
           ("RightLeg",-2,6,4,12,4,0,16,0,32),("LeftLeg",2,6,4,12,4,16,48,0,48)]
    for index,(name,cx,cz,w,h,d,u,v,uo,vo) in enumerate(parts):
        for outer in (False,True):
            if outer:u,v=uo,vo
            r=(.5 if index==0 else .25) if outer else 0
            x,X=cx-w/2-r,cx+w/2+r
            y,Y=-d/2-r,d/2+r
            z,Z=cz-h/2-r,cz+h/2+r
            pts=[(x,y,Z),(X,y,Z),(X,y,z),(x,y,z),(x,Y,Z),(X,Y,Z),(X,Y,z),(x,Y,z)]
            # UV corners start at the upper left and run clockwise
            sides=[((0,1,2,3),u+d,v+d,w,h),((5,4,7,6),u+2*d+w,v+d,w,h),
                   ((4,0,3,7),u,v+d,d,h),((1,5,6,2),u+d+w,v+d,d,h),
                   ((4,5,1,0),u+d,v,w,d),((3,2,6,7),u+d+w,v,w,d)]
            mesh=bpy.data.meshes.new(name)
            mesh.from_pydata(pts,[],[tuple(reversed(f[0])) for f in sides]);mesh.update()
            obj=bpy.data.objects.new(name+(".Outer" if outer else ".Base"),mesh)
            group.objects.link(obj)
            obj.display_type="WIRE" if outer else "SOLID"
            layer=mesh.uv_layers.new(name="Skin64")
            for poly,(_,a,b,sw,sh) in zip(mesh.polygons,sides):
                for li,(i,j) in zip(reversed(poly.loop_indices),[(a,b),(a+sw,b),(a+sw,b+sh),(a,b+sh)]):
                    layer.data[li].uv=(i/64,1-j/64)
            for poly in mesh.polygons:
                corners=[]
                for li in reversed(poly.loop_indices):
                    pt=mesh.vertices[mesh.loops[li].vertex_index].co
                    uv=layer.data[li].uv
                    corners.append([*pt,round(64*uv.x),round(64*(1-uv.y))])
                out.append(dict(Slim=slim,Outer=outer,Part=index,Corners=corners))
    group.hide_viewport=slim
    group.hide_render=slim
with open(os.path.join(root,"mesh.json"),"w") as f:json.dump(out,f,separators=(',',':'))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root,"Atanor.blend"),compress=True)
