using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;
using UnityEngine;

namespace TrafficSim.Rendering
{
    internal sealed class JunctionView : IDisposable
    {
        public readonly Junction Junction;
        public readonly JunctionGeometry Geometry;
        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly WorldFrame frame;
        private readonly WorldPicker picker;
        private readonly bool registered;
        private readonly List<LineRenderer> paths=new List<LineRenderer>();
        private readonly Vector3[] positions;
        private readonly int[] triangles;
        public JunctionView(Junction junction,JunctionGeometry geometry,Transform parent,WorldFrame frame,WorldPicker picker,Material asphalt,Material marking,Material guide,bool registered)
        {
            Junction=junction;Geometry=geometry;this.frame=frame;this.picker=picker;this.registered=registered;
            root=new GameObject(registered?"Skrzyżowanie":"Junction preview");root.transform.SetParent(parent,false);
            Vector3 Local(WorldPoint p)=>new Vector3((float)(p.X-junction.Centre.X),(float)(p.Y-junction.Centre.Y+(junction.Settings.Roundabout?.FlushPorts==true?0.05:0.04)),(float)(p.Z-junction.Centre.Z));
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var surface=new List<int>();var shoulder=new List<int>();var border=new List<int>();
            foreach(var region in geometry.Surfaces)
            {
                int first=vertices.Count;vertices.AddRange(region.Vertices.Select(p=>Local(p)-(junction.Roundabout!=null && region.Kind==JunctionSurfaceKind.TraversableIsland ? Vector3.up*(float)junction.Settings.Roundabout.ApronHeight:Vector3.zero)));uv.AddRange(Enumerable.Repeat(Vector2.one,region.Vertices.Count));
                var color=region.Kind==JunctionSurfaceKind.Shoulder?new Color(0.18f,0.2f,0.21f):region.Kind==JunctionSurfaceKind.RaisedIsland?new Color(0.58f,0.63f,0.5f):region.Kind==JunctionSurfaceKind.TraversableIsland?(junction.Roundabout!=null?Color.white:new Color(0.58f,0.53f,0.43f)):region.Kind==JunctionSurfaceKind.PaintedIsland?new Color(0.16f,0.18f,0.19f):Color.white;
                colors.AddRange(Enumerable.Repeat(color,region.Vertices.Count));
                (region.Kind==JunctionSurfaceKind.Carriageway || junction.Roundabout!=null && region.Kind==JunctionSurfaceKind.TraversableIsland ? surface:shoulder).AddRange(region.Triangles.Select(i=>i+first));
            }
            void Strip(WorldPoint from,WorldPoint to,double height,float halfWidth,Color color)
            {
                var a=Local(from)+Vector3.up*(float)height;var b=Local(to)+Vector3.up*(float)height;var side=Vector3.Cross((b-a).normalized,Vector3.up)*halfWidth;int first=vertices.Count;
                vertices.AddRange(new[]{a-side,b-side,a+side,b+side});uv.AddRange(Enumerable.Repeat(Vector2.one,4));colors.AddRange(Enumerable.Repeat(color,4));border.AddRange(new[]{first,first+2,first+1,first+2,first+3,first+1});
            }
            foreach(var island in geometry.Islands)
            {
                var contour=island.Contour;var data=island.Island; if(junction.Roundabout!=null && data.Id==junction.Roundabout.Apron)continue;double height=data.Kind==JunctionIslandKind.Painted?0.018:data.Height;
                WorldPoint World(Point2d p)=>new WorldPoint(junction.Centre.X+p.X,junction.Centre.Y,junction.Centre.Z+p.Y);
                for(int i=0;i<contour.Count;i++)
                {
                    var a=contour[i];var b=contour[(i+1)%contour.Count];Strip(World(a),World(b),height+0.01,0.07f,Color.white);
                    if(data.Kind==JunctionIslandKind.Painted)continue;
                    int first=vertices.Count;var p=Local(World(a));var q=Local(World(b));vertices.AddRange(new[]{p,p+Vector3.up*(float)height,q,q+Vector3.up*(float)height});uv.AddRange(Enumerable.Repeat(Vector2.one,4));colors.AddRange(Enumerable.Repeat(new Color(0.38f,0.4f,0.36f),4));shoulder.AddRange(new[]{first,first+1,first+2,first+2,first+1,first+3});
                }
                if(data.Kind==JunctionIslandKind.Painted)
                {
                    double lo=contour.Min(p=>p.X)-1,hi=contour.Max(p=>p.X)+1;var stripes=new List<IReadOnlyList<Point2d>>();
                    for(double s=contour.Min(p=>p.X+p.Y)-1;s<=contour.Max(p=>p.X+p.Y)+1;s+=1.4)stripes.Add(new[]{new Point2d(lo,s-lo),new Point2d(hi,s-hi),new Point2d(hi,s-hi+0.16),new Point2d(lo,s-lo+0.16)});
                    var clipped=PolygonBackend.Combine(stripes,new[]{contour},PolygonOperation.Intersection);var hatch=PolygonBackend.Triangulate(clipped);int first=vertices.Count;
                    vertices.AddRange(hatch.Vertices.Select(p=>Local(World(p))+Vector3.up*0.02f));uv.AddRange(Enumerable.Repeat(Vector2.one,hatch.Vertices.Count));colors.AddRange(Enumerable.Repeat(Color.white,hatch.Vertices.Count));border.AddRange(hatch.Triangles.Select(i=>i+first));
                }
            }
            foreach(var line in geometry.EdgeLines)for(int index=1;index<line.Count;index++)
            {
                var a=Local(line[index-1])+Vector3.up*0.015f;var b=Local(line[index])+Vector3.up*0.015f;var side=Vector3.Cross((b-a).normalized,Vector3.up)*0.055f;int first=vertices.Count;
                vertices.AddRange(new[]{a-side,b-side,a+side,b+side});uv.AddRange(Enumerable.Repeat(Vector2.one,4));colors.AddRange(Enumerable.Repeat(Color.white,4));border.AddRange(new[]{first,first+2,first+1,first+2,first+3,first+1});
            }
            positions=vertices.ToArray();triangles=geometry.Triangles.ToArray();
            mesh=new Mesh{name="Junction surface",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,vertices=positions,normals=Enumerable.Repeat(Vector3.up,positions.Length).ToArray(),uv=uv.ToArray(),colors=colors.ToArray()};
            mesh.subMeshCount=3;mesh.SetTriangles(surface,0);mesh.SetTriangles(border,1);mesh.SetTriangles(shoulder,2);mesh.RecalculateNormals();mesh.RecalculateBounds();root.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterials=new[]{asphalt,marking,marking};renderer.shadowCastingMode=registered?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=true;
            foreach(var movement in junction.Movements)
            {
                var axis=geometry.Paths[movement.Id];
                void Line(string name,Vector3[] points)
                {
                    var go=new GameObject(name);go.transform.SetParent(root.transform,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=guide;line.useWorldSpace=false;
                    line.positionCount=points.Length;line.SetPositions(points);line.widthMultiplier=0.13f;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",movement.Enabled?new Color(0.35f,0.9f,1):new Color(0.85f,0.32f,0.25f));line.SetPropertyBlock(block);paths.Add(line);
                }
                Line("Tor pasa",axis.Samples.Select(s=>Local(s.Point)+Vector3.up*0.08f).ToArray());
                double parameter=axis.ParameterAtStation(axis.Length*0.55);var p=Local(axis.PointAt(parameter))+Vector3.up*0.09f;var t=axis.AxisDerivative(parameter).Normalized;
                var forward=new Vector3((float)t.X,0,(float)t.Z);var right=Vector3.Cross(Vector3.up,forward);
                Line("Kierunek ruchu",new[]{p-forward*1.3f-right*0.65f,p,p-forward*1.3f+right*0.65f});
            }
            foreach(var ring in geometry.CirculationPaths.Values)
            {
                void RingLine(Vector3[] points)
                {
                    var go=new GameObject("Kierunek obwiedni");go.transform.SetParent(root.transform,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=guide;line.useWorldSpace=false;line.positionCount=points.Length;line.SetPositions(points);line.widthMultiplier=0.16f;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",new Color(0.35f,0.9f,1));line.SetPropertyBlock(block);paths.Add(line);
                }
                RingLine(ring.Samples.Select(s=>Local(s.Point)+Vector3.up*0.08f).ToArray());double parameter=ring.ParameterAtStation(ring.Length*0.5);var point=Local(ring.PointAt(parameter))+Vector3.up*0.1f;var t=ring.AxisDerivative(parameter).Normalized;var f=new Vector3((float)t.X,0,(float)t.Z);var right=Vector3.Cross(Vector3.up,f);
                RingLine(new[]{point-f*1.1f-right*0.6f,point,point-f*1.1f+right*0.6f});
            }
            Rebase();SetPaths(false);if(registered)picker.Register(junction.Id,junction.Id,null,PickKind.Junction,geometry.Bounds,Raycast);
        }
        public void Rebase(){if(root)root.transform.position=frame.ToLocal(Junction.Centre);}
        public void SetPaths(bool visible){foreach(var path in paths)if(path)path.enabled=visible;}
        public void Tint(Color color,bool preview=false)
        {if(!renderer)return;var block=new MaterialPropertyBlock();block.SetColor(preview?"_BaseColor":"_Tint",color);renderer.SetPropertyBlock(block);}
        public void Visible(bool visible){if(root)root.SetActive(visible);}
        private WorldPoint? Raycast(Ray ray)
        {
            if(!root)return null;var plane=new Plane(Vector3.up,root.transform.position+Vector3.up*0.04f);if(!plane.Raycast(ray,out float d))return null;
            var point=frame.ToDocument(ray.GetPoint(d));var shape=Geometry.Outline.Select(p=>new Point2d(p.X-Junction.Centre.X,p.Z-Junction.Centre.Z)).ToArray();
            return LassoGeometry.Contains(shape,new Point2d(point.X-Junction.Centre.X,point.Z-Junction.Centre.Z))?point:(WorldPoint?)null;
        }
        public void Dispose()
        {
            if(registered)picker.Remove(Junction.Id);
            void Release(UnityEngine.Object item){if(!item)return;if(Application.isPlaying)UnityEngine.Object.Destroy(item);else UnityEngine.Object.DestroyImmediate(item);}
            Release(root);Release(mesh);
        }
    }
}
