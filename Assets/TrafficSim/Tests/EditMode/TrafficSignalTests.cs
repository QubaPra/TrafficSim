using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Commands;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class TrafficSignalTests
    {
        [Test]
        public void GroupMembershipDoesNotSynchronizeColorsAndLegacyLoadingRetainsVisibleColor()
        {
            var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();var group=new SignalGroup(EntityId.New(),"Node",SignalKind.Vehicle,SignalAspect.Green);
            var a=new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0],group:group.Id,aspect:SignalAspect.Red);var b=new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[1],group:group.Id,aspect:SignalAspect.Green);map=With(map,group,a,b);
            var data=TrafficSignals.Resolve(map);Assert.That(data.Single(s=>s.Head.Id==a.Id).Aspect,Is.EqualTo(SignalAspect.Red));Assert.That(data.Single(s=>s.Head.Id==b.Id).Aspect,Is.EqualTo(SignalAspect.Green));
            var current=MapJson.Serialize(map);var legacy=System.Text.RegularExpressions.Regex.Replace(current,"(\"schemaVersion\"\\s*:\\s*)"+MapJson.CurrentSchemaVersion,"${1}18");Assert.That(legacy,Is.Not.EqualTo(current));
            legacy=System.Text.RegularExpressions.Regex.Replace(legacy,"\"roadSigns\"\\s*:\\s*\\[\\]\\s*,?","");legacy=legacy.Replace(",}","}");var migrated=MapJson.Deserialize(legacy);Assert.That(TrafficSignals.Resolve(migrated).All(s=>s.Aspect==SignalAspect.Green),Is.True);
            Assert.That(TrafficSignals.Resolve(MapJson.Deserialize(current)).Single(s=>s.Head.Id==a.Id).Aspect,Is.EqualTo(SignalAspect.Red));
        }
        private static MapDocument Node()
        {var map=MapDocument.Create("Signals");var p=JunctionGenerator.Create(map,default,new JunctionSettings());return map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction),1);}
        private static MapDocument With(MapDocument map,params MapEntity[] entities)=>map.WithEntities(map.Entities.Values.Where(e=>!entities.Any(v=>v.Id==e.Id)).Concat(entities),map.Revision+1);
        private static (MapDocument map,PedestrianCrossing crossing) Crossing()
        {var p=RoadProfiles.Create(6).Instantiate();var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Pedestrian signals",AlignmentSegment.Line(default,new WorldPoint(100,0,0)),p.Lanes,0,0));var c=new PedestrianCrossing(EntityId.New(),road.Id,50,4,true);return(MapDocument.Create("Refuge").WithEntities(new MapEntity[]{road,c},1),c);}
        [TestCase(SignalAspect.Off)][TestCase(SignalAspect.Red)][TestCase(SignalAspect.RedYellow)][TestCase(SignalAspect.Yellow)][TestCase(SignalAspect.Green)]
        public void VehicleGroupRetainsMembershipAndExportsAuthoredHeadState(SignalAspect aspect)
        {var map=Node();var node=map.Entities.Values.OfType<Junction>().Single();var group=new SignalGroup(EntityId.New(),"A",SignalKind.Vehicle,aspect);var a=new SignalHead(EntityId.New(),SignalKind.Vehicle,node.Arms[0],group:group.Id,aspect:aspect);var b=new SignalHead(EntityId.New(),SignalKind.Vehicle,node.Arms[1],group:group.Id,aspect:aspect);map=With(map,group,a,b);var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero);Assert.That(result.Snapshot.Signals.Count,Is.EqualTo(2));foreach(var s in result.Snapshot.Signals){Assert.That(s.Aspect,Is.EqualTo(aspect));Assert.That(s.Movements,Is.EquivalentTo(node.Movements.Where(m=>m.Enabled&&m.From.RoadId==s.Head.Target).Select(m=>m.Id)));Assert.That(s.Stops.All(c=>c.StopStation>=0),Is.True);}Assert.That(result.Snapshot.SignalGroups.Single().Id,Is.EqualTo(group.Id));}
        [Test]
        public void PedestrianRefugeHasIndependentStagesAndTwoBoardsPerStage()
        {var (map,c)=Crossing();var a=new SignalHead(EntityId.New(),SignalKind.Pedestrian,c.Id,0,aspect:SignalAspect.Red);var b=new SignalHead(EntityId.New(),SignalKind.Pedestrian,c.Id,1,aspect:SignalAspect.Green);map=With(map,a,b);var data=TrafficSignals.Resolve(map);Assert.That(data.Count,Is.EqualTo(2));Assert.That(data.All(s=>s.Boards.Count==2),Is.True);var axis=AlignmentTable.Build(((Road)map.Entities[c.RoadId]).Alignment,((Road)map.Entities[c.RoadId]).Elevation);foreach(var s in data){Assert.That(axis.StationAtParameter(axis.NearestParameter(s.Boards[0])),Is.LessThan(c.Station-c.Width/2));Assert.That(axis.StationAtParameter(axis.NearestParameter(s.Boards[1])),Is.GreaterThan(c.Station+c.Width/2));}Assert.That(data.SelectMany(s=>s.CrossedLanes),Is.EquivalentTo(((Road)map.Entities[c.RoadId]).Lanes.Where(l=>l.IsTrafficLane).Select(l=>l.Id)));Assert.That(data.Single(s=>s.Head.Id==a.Id).PedestrianPath.Last(),Is.EqualTo(data.Single(s=>s.Head.Id==b.Id).PedestrianPath.First()));Assert.Throws<ArgumentException>(()=>With(map,new PedestrianCrossing(c.Id,c.RoadId,50,4,false)));}
        [Test]
        public void MissingReferencesDuplicatesAndMixedGroupsAreRejectedAtomically()
        {var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();var head=new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0]);map=With(map,head);Assert.Throws<ArgumentException>(()=>With(map,new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0])));Assert.Throws<ArgumentException>(()=>With(map,head.With(EntityId.New(),SignalAspect.Red)));var wrong=new SignalGroup(EntityId.New(),"Pedestrian",SignalKind.Pedestrian);Assert.Throws<ArgumentException>(()=>With(map,wrong,head.With(wrong.Id,SignalAspect.Red)));Assert.Throws<ArgumentException>(()=>With(map,new SignalHead(EntityId.New(),SignalKind.Vehicle,EntityId.New())));Assert.That(map.Entities[head.Id],Is.SameAs(head));}
        [TestCase(SignalAspect.Yellow)][TestCase(SignalAspect.RedYellow)]
        public void PedestrianYellowStatesAreRejected(SignalAspect aspect)
        {Assert.Throws<ArgumentException>(()=>new SignalGroup(EntityId.New(),"No",SignalKind.Pedestrian,aspect));Assert.Throws<ArgumentException>(()=>new SignalHead(EntityId.New(),SignalKind.Pedestrian,EntityId.New(),aspect:aspect));}
        [Test]
        public void CrossingSplitPreservesItsSignalsAndGroup()
        {var (map,c)=Crossing();var g=new SignalGroup(EntityId.New(),"Crossing",SignalKind.Pedestrian);var h=new SignalHead(EntityId.New(),SignalKind.Pedestrian,c.Id,group:g.Id);map=With(map,g,h);var plan=RoadTopologyEditing.Split(map,c.RoadId,20);var next=plan.Apply(map,3);Assert.That(next.Entities[h.Id],Is.SameAs(h));Assert.That(TrafficSignals.Resolve(next).Single().Head.Target,Is.EqualTo(c.Id));Assert.That(((PedestrianCrossing)next.Entities[c.Id]).Station,Is.EqualTo(30).Within(1e-6));}
        [Test]
        public void DeletingCrossingCascadesOnlyHeadsAndUndoRestoresEverything()
        {var (map,c)=Crossing();var g=new SignalGroup(EntityId.New(),"Crossing",SignalKind.Pedestrian);var h=new SignalHead(EntityId.New(),SignalKind.Pedestrian,c.Id,group:g.Id);map=With(map,g,h);var history=new EditHistory(map);var ids=TrafficSignals.DependentDeletes(map,new[]{c.Id});history.Execute("Delete crossing",ids.Select(EntityEdit.Delete),history.Document.Revision);Assert.That(history.Document.Entities.ContainsKey(h.Id),Is.False);Assert.That(history.Document.Entities.ContainsKey(g.Id),Is.True);Assert.That(history.Document.Entities.ContainsKey(c.RoadId),Is.True);history.Undo();Assert.That(TrafficSignals.Resolve(history.Document).Single().Head.Id,Is.EqualTo(h.Id));history.Redo();Assert.That(history.Document.Entities.ContainsKey(h.Id),Is.False);}
        [Test]
        public void JunctionRebuildKeepsSignalIdentitiesAndFollowsGeometry()
        {var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();var h=new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0]);map=With(map,h);var before=TrafficSignals.Resolve(map).Single().Boards[0];var plan=JunctionEditing.Rebuild(map,j,j.Settings.WithGlobal(yaw:5));var next=plan.Apply(map,3);var after=TrafficSignals.Resolve(next).Single();Assert.That(after.Head,Is.SameAs(h));Assert.That(after.Boards[0],Is.Not.EqualTo(before));Assert.That(after.Movements.Count,Is.GreaterThan(0));}
        [Test]
        public void RemovingApproachRemovesOnlyItsSignal()
        {var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();var expanded=JunctionEditing.AddApproach(map,j,new JunctionApproach(90,distance:35));map=expanded.Apply(map,2);j=expanded.Junction;var h=new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0]);map=With(map,h);var next=JunctionEditing.RemoveApproach(map,j,0).Apply(map,3);Assert.That(next.Entities.ContainsKey(h.Id),Is.False);}
        [Test]
        public void V16FixtureMigratesAndV17KeepsGroupsHeadsAndHash()
        {var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v16.json"));var map=MapJson.Deserialize(text);Assert.That(map.Entities.Values.OfType<SignalHead>(),Is.Empty);var c=map.Entities.Values.OfType<PedestrianCrossing>().Single();var g=new SignalGroup(EntityId.New(),"P1",SignalKind.Pedestrian,SignalAspect.Green);var h=new SignalHead(EntityId.New(),SignalKind.Pedestrian,c.Id,group:g.Id,aspect:SignalAspect.Green);map=With(map,g,h);var next=MapJson.Deserialize(MapJson.Serialize(map));Assert.That(((SignalHead)next.Entities[h.Id]).Group,Is.EqualTo(g.Id));Assert.That(TrafficSignals.Resolve(next).Single().Aspect,Is.EqualTo(SignalAspect.Green));Assert.That(NetworkCompiler.Compile(next).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map).Snapshot.Fingerprint));}
        [Test]
        public void ColorChangesFingerprintButGroupRenameDoesNot()
        {var (map,c)=Crossing();var g=new SignalGroup(EntityId.New(),"P1",SignalKind.Pedestrian);var h=new SignalHead(EntityId.New(),SignalKind.Pedestrian,c.Id,group:g.Id);map=With(map,g,h);var original=NetworkCompiler.Compile(map).Snapshot.Fingerprint;var renamed=With(map,new SignalGroup(g.Id,"Changed",g.Kind,g.Aspect));Assert.That(NetworkCompiler.Compile(renamed).Snapshot.Fingerprint,Is.EqualTo(original));var green=With(map,h.With(g.Id,SignalAspect.Green));Assert.That(NetworkCompiler.Compile(green).Snapshot.Fingerprint,Is.Not.EqualTo(original));Assert.That(TrafficSignals.Resolve(map).Single().Aspect,Is.EqualTo(SignalAspect.Red));}
        [Test]
        public void ConflictingManualGreensWarnWithoutPreventingPreview()
        {var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();map=With(map,j.Arms.Select(a=>(MapEntity)new SignalHead(EntityId.New(),SignalKind.Vehicle,a,aspect:SignalAspect.Green)).ToArray());var compiled=NetworkCompiler.Compile(map);Assert.That(compiled.Snapshot,Is.Not.Null);Assert.That(compiled.Issues.Any(i=>i.Code=="ConflictingManualGreens"),Is.True);}
        [Test]
        public void ReadinessDoesNotMistakeManualColorsForAnAutomaticProgram()
        {var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();map=With(map,new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0]));var draft=NetworkCompiler.Compile(map);Assert.That(draft.Issues.Single(i=>i.Code=="ManualSignalsOnly").Severity,Is.EqualTo(NetworkSeverity.Warning));var ready=NetworkCompiler.Compile(map,new NetworkCompileOptions(simulationReadiness:true));Assert.That(ready.Snapshot,Is.Not.Null);Assert.That(ready.Issues.Single(i=>i.Code=="ManualSignalsOnly").Severity,Is.EqualTo(NetworkSeverity.Error));Assert.That(ready.ReadyForSimulation,Is.False);}
        [Test]
        public void SignalRenderingSurvivesDestroyedParentAndDoubleDispose()
        {var map=Node();var j=map.Entities.Values.OfType<Junction>().Single();map=With(map,new SignalHead(EntityId.New(),SignalKind.Vehicle,j.Arms[0]));var root=new UnityEngine.GameObject("Signal test");var cameraObject=new UnityEngine.GameObject("Signal camera");var camera=cameraObject.AddComponent<UnityEngine.Camera>();camera.orthographic=true;var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));TrafficSim.Rendering.RoadRenderWorld world=null;try{world=new TrafficSim.Rendering.RoadRenderWorld(root.transform,new TrafficSim.UnityAdapters.WorldFrame(),new TrafficSim.UnityAdapters.WorldPicker(),camera,material,material,material);world.Synchronize(map,j.Id);world.Update();UnityEngine.Object.DestroyImmediate(root);Assert.DoesNotThrow(()=>world.Dispose());Assert.DoesNotThrow(()=>world.Dispose());}finally{world?.Dispose();if(root)UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(material);}}
    }
}
