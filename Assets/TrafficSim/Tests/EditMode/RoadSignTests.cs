using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;
namespace TrafficSim.Tests
{
    public sealed class RoadSignTests
    {
        private static (MapDocument map,Road road) RoadMap()
        {var profile=RoadProfiles.Create(0).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Signs",AlignmentSegment.Line(default,new WorldPoint(100,0,0)),profile.Lanes,0,0));return(MapDocument.Create("Signs").WithEntities(new MapEntity[]{road},1),road);}
        [Test]
        public void VisualBoardsPersistWithoutAddingSpeedRulesOrChangingRoutingFingerprint()
        {
            var (map,road)=RoadMap();var original=NetworkCompiler.Compile(map).Snapshot.Fingerprint;
            var signs=Enum.GetValues(typeof(RoadSignKind)).Cast<RoadSignKind>().Select((kind,i)=>new RoadSign(EntityId.New(),road.Id,20+i*10,LaneDirection.AlongAlignment,kind,i==1)).ToArray();
            map=map.WithEntities(map.Entities.Values.Concat(signs),2);var next=MapJson.Deserialize(MapJson.Serialize(map));
            Assert.That(next.Entities.Values.OfType<RoadSign>().Select(s=>s.Code),Is.EquivalentTo(signs.Select(s=>s.Code)));Assert.That(next.Entities.Values.OfType<SpeedLimit>(),Is.Empty);Assert.That(NetworkCompiler.Compile(next).Snapshot.Fingerprint,Is.EqualTo(original));
        }
        [Test]
        public void SplitAndReverseRemapVisualSignsWithoutChangingIdentityOrMeaning()
        {
            var (map,road)=RoadMap();var sign=new RoadSign(EntityId.New(),road.Id,70,LaneDirection.AlongAlignment,RoadSignKind.BuiltUp,true);map=map.WithEntities(map.Entities.Values.Append(sign),2);
            var split=RoadTopologyEditing.Split(map,road.Id,40);var next=split.Apply(map,3);var changed=(RoadSign)next.Entities[sign.Id];Assert.That(changed.Station,Is.EqualTo(30).Within(.001));Assert.That(changed.End,Is.True);
            var reverse=sign.WithAnchor(road.Id,100-sign.Station,true);Assert.That(reverse.Id,Is.EqualTo(sign.Id));Assert.That(reverse.Direction,Is.EqualTo(LaneDirection.AgainstAlignment));Assert.That(reverse.Station,Is.EqualTo(30));
        }
        [Test]
        public void ArrowPresenceAndIndependentStatePersistAndAffectCompiledSemantics()
        {
            var map=MapDocument.Create("Arrow");var proposal=JunctionGenerator.Create(map,default,JunctionTemplates.Create(0));Assert.That(proposal.Valid,Is.True,proposal.Error);var head=new SignalHead(EntityId.New(),SignalKind.Vehicle,proposal.Junction.Arms[0],aspect:SignalAspect.Red,rightArrowPresent:true,rightArrowOn:true);
            map=map.WithEntities(proposal.Roads.Cast<MapEntity>().Append(proposal.Junction).Append(head),1);var next=MapJson.Deserialize(MapJson.Serialize(map));var restored=(SignalHead)next.Entities[head.Id];Assert.That(restored.RightArrowPresent&&restored.RightArrowOn,Is.True);Assert.That(restored.Aspect,Is.EqualTo(SignalAspect.Red));Assert.That(restored.With(null,SignalAspect.Green).RightArrowOn,Is.True);
            var off=new SignalHead(head.Id,head.Kind,head.Target,rightArrowPresent:true);var other=next.WithEntities(next.Entities.Values.Where(e=>e.Id!=head.Id).Append(off),2);Assert.That(NetworkCompiler.Compile(other).Snapshot.Fingerprint,Is.Not.EqualTo(NetworkCompiler.Compile(next).Snapshot.Fingerprint));Assert.Throws<ArgumentException>(()=>new SignalHead(EntityId.New(),SignalKind.Pedestrian,EntityId.New(),rightArrowPresent:true));
        }
        [Test]
        public void RenderingEditsPreservePickTargetsForSpeedAndAreaBoards()
        {
            var (map,road)=RoadMap();var speed=new SpeedLimit(EntityId.New(),road.Id,null,20,new MeasuredValue(50/3.6,DataStatus.Manual),direction:LaneDirection.AlongAlignment);var area=new RoadSign(EntityId.New(),road.Id,60,LaneDirection.AlongAlignment,RoadSignKind.Expressway);map=map.WithEntities(map.Entities.Values.Append(speed).Append(area),2);
            var root=new UnityEngine.GameObject("Sign pick regression");var camera=new UnityEngine.GameObject("Camera");var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));
            var type=typeof(TrafficSim.Rendering.RoadRenderWorld).Assembly.GetType("TrafficSim.Rendering.RoadSignLayer");var layer=Activator.CreateInstance(type,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic,null,new object[]{root.transform,camera.AddComponent<UnityEngine.Camera>(),new TrafficSim.UnityAdapters.WorldFrame(),new TrafficSim.UnityAdapters.WorldPicker(),material},null);
            try
            {
                var geometry=new System.Collections.Generic.Dictionary<EntityId,RoadGeometry>{{road.Id,RoadGeometry.Build(road)}};type.GetMethod("Synchronize").Invoke(layer,new object[]{map,geometry});var signs=(System.Collections.IDictionary)type.GetField("signs",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(layer);var targets=signs.Values.Cast<object>().Select(s=>(EntityId)s.GetType().GetField("Target").GetValue(s)).ToArray();
                var next=map.WithEntities(map.Entities.Values.Where(e=>e.Id!=speed.Id&&e.Id!=area.Id).Append(new SpeedLimit(speed.Id,road.Id,null,20,new MeasuredValue(70/3.6,DataStatus.Manual),direction:LaneDirection.AlongAlignment)).Append(new RoadSign(area.Id,road.Id,60,area.Direction,area.Kind,true)),3);type.GetMethod("Synchronize").Invoke(layer,new object[]{next,geometry});var after=signs.Values.Cast<object>().Select(s=>(EntityId)s.GetType().GetField("Target").GetValue(s)).ToArray();Assert.That(after,Is.EquivalentTo(targets));
                var viewCamera=camera.GetComponent<UnityEngine.Camera>();viewCamera.orthographic=true;
                foreach(float tilt in new[]{55f,90f})foreach(float zoom in new[]{10f,100f,1000f})
                {
                    viewCamera.transform.rotation=UnityEngine.Quaternion.Euler(tilt,0,0);viewCamera.orthographicSize=zoom;
                    type.GetMethod("Update").Invoke(layer,new object[]{false,null,false,0d});
                    foreach(var sign in signs.Values)
                    {
                        var board=(UnityEngine.GameObject)sign.GetType().GetField("board",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(sign);
                        Assert.That(board.transform.localScale.x,Is.EqualTo(1).Within(.001),"Zoom must not enlarge a world sign.");
                        Assert.That(board.GetComponent<UnityEngine.MeshRenderer>().bounds.min.y,Is.GreaterThan(0),"Billboard stays above its road deck.");
                        var leader=(UnityEngine.LineRenderer)sign.GetType().GetField("leader",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(sign);
                        for(int i=0;i<leader.positionCount;i++)Assert.That(leader.transform.TransformPoint(leader.GetPosition(i)).y,Is.EqualTo(.05f).Within(.001),"Anchor line lies on the road, independent of the billboard tilt.");
                    }
                }

            }
            finally {((IDisposable)layer).Dispose();UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(camera);UnityEngine.Object.DestroyImmediate(material);}
        }
        [Test]
        public void CurvedRoadCrossingHasAConstantRectangularFootprint()
        {
            var profile=RoadProfiles.Create(0).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Curve",AlignmentSegment.Bezier(default,new WorldPoint(30,0,0),new WorldPoint(60,0,30),new WorldPoint(60,0,60)),profile.Lanes,0,0));var axis=AlignmentTable.Build(road.Alignment,road.Elevation);var crossing=new PedestrianCrossing(EntityId.New(),road.Id,axis.Length/2,4);var g=CrossingGeometry.Build(crossing,road);double a=crossing.Station-2,b=crossing.Station+2;int last=road.Lanes.Count-1;var left=Vector3d.Between(g.Point(a,0,0),g.Point(b,0,0));var right=Vector3d.Between(g.Point(a,last,1),g.Point(b,last,1));var across=Vector3d.Between(g.Point(a,0,0),g.Point(a,last,1));Assert.That(left.Length,Is.EqualTo(4).Within(.001));Assert.That(Vector3d.Between(new WorldPoint(left.X,left.Y,left.Z),new WorldPoint(right.X,right.Y,right.Z)).Length,Is.LessThan(.001));Assert.That(Math.Abs(Vector3d.Dot(left,across)),Is.LessThan(.001));
        }
    }
}
