using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class JunctionTrafficTests
    {
        private static (MapDocument map,Junction node) Node(int lanes=1,bool roundabout=false)
        {var map=MapDocument.Create("Traffic controls");var p=JunctionGenerator.Create(map,default,roundabout?JunctionTemplates.Create(3):new JunctionSettings(lanesPerDirection:lanes));Assert.That(p.Valid,Is.True,p.Error);map=map.WithEntities(p.Roads.Cast<MapEntity>().Append(p.Junction).Concat(roundabout?RoundaboutGenerator.Continuations(p.Junction,p.Roads.ToDictionary(r=>r.Id)):Array.Empty<LaneConnection>()),1);return(map,p.Junction);}
        private static MapDocument Put(MapDocument map,Junction j)=>map.WithEntities(map.Entities.Values.Select(e=>e.Id==j.Id?j:e),map.Revision+1);
        private static JunctionControl Rule(Junction j,int arm,JunctionPriority kind,EntityId? lane=null,double? setback=null,double offset=0)=>new JunctionControl(EntityId.New(),j.Arms[arm],lane,kind,setback,offset);
        [Test]
        public void UnconfiguredActiveInputsWarnInDraftAndBlockReadinessWithoutLosingSnapshot()
        {var (map,j)=Node();var draft=NetworkCompiler.Compile(map);var ready=NetworkCompiler.Compile(map,new NetworkCompileOptions(true));Assert.That(draft.ErrorCount,Is.Zero);Assert.That(draft.Issues.Any(i=>i.Code=="UnconfiguredPriority"&&i.Severity==NetworkSeverity.Warning),Is.True);Assert.That(ready.Issues.Any(i=>i.Code=="UnconfiguredPriority"&&i.Severity==NetworkSeverity.Error),Is.True);Assert.That(ready.Snapshot,Is.Not.Null);Assert.That(ready.Snapshot.Fingerprint,Is.EqualTo(draft.Snapshot.Fingerprint));}
        [Test]
        public void LaneOverrideWinsWithoutChangingOtherInputLanes()
        {var (map,j)=Node(2);var road=(Road)map.Entities[j.Arms[0]];var lane=road.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);var all=Rule(j,0,JunctionPriority.Yield);var one=Rule(j,0,JunctionPriority.Stop,lane.Id);map=Put(map,j.WithControls(new[]{all,one}));var result=JunctionTraffic.Resolve(map).Where(c=>c.Approach==road.Id).ToArray();Assert.That(result.Count(c=>c.Priority==JunctionPriority.Stop),Is.EqualTo(1));Assert.That(result.Count(c=>c.Priority==JunctionPriority.Yield),Is.EqualTo(1));Assert.That(result.Single(c=>c.Lane==lane.Id).Rule.Id,Is.EqualTo(one.Id));}
        [Test]
        public void AutomaticStopLineUsesExternalRoadRatherThanStretchingTheSocket()
        {
            var (map,j)=Node();var arm=(Road)map.Entities[j.Arms[0]];var frame=new RoadEndpointEditing.EndFrame(arm,RoadEnd.End);var end=(frame.Tangent*80).AddTo(frame.Point);var profile=RoadProfiles.Continuation(arm,false,frame.Axis.Length).Instantiate();var road=profile.Apply(RoadAuthoring.Segment(EntityId.New(),"Access",AlignmentSegment.Line(frame.Point,end),profile.Lanes,0,0));var roads=map.Entities.Values.OfType<Road>().Append(road).ToArray();var links=new RoadPorts(roads,junctions:new[]{j}).Connections(Array.Empty<LaneConnection>(),roads.Select(r=>r.Id).ToHashSet());var rule=Rule(j,0,JunctionPriority.Stop);j=j.WithControls(new[]{rule});map=map.WithEntities(roads.Cast<MapEntity>().Append(j).Concat(links),2);var line=JunctionTraffic.Resolve(map).Single(c=>c.Approach==arm.Id);Assert.That(line.StopRoad,Is.EqualTo(road.Id));Assert.That(line.StopStation,Is.EqualTo(0.75).Within(1e-6));Assert.That(line.HasLine,Is.True);Assert.That(Vector3d.Between(line.Left,line.Right).HorizontalLength,Is.EqualTo(3.26).Within(1e-7));
        }
        [Test]
        public void AutomaticFreeSocketFallsBackToEntryButManualOutOfRangeIsReported()
        {var (map,j)=Node();j=j.WithControls(new[]{Rule(j,0,JunctionPriority.Stop)});map=Put(map,j);var a=JunctionTraffic.Resolve(map).Single(c=>c.Approach==j.Arms[0]);Assert.That(a.StopStation,Is.Zero);var bad=j.WithControls(new[]{Rule(j,0,JunctionPriority.Stop,setback:10)});map=Put(map,bad);var draft=NetworkCompiler.Compile(map);Assert.That(draft.Issues.Any(i=>i.Code=="StopLineOutsideApproach"),Is.True);Assert.That(NetworkCompiler.Compile(map,new NetworkCompileOptions(true)).Issues.Any(i=>i.Code=="StopLineOutsideApproach"&&i.Severity==NetworkSeverity.Error),Is.True);}
        [Test]
        public void SignsCreateDirectedPrecedenceForActualConflictingMovements()
        {var (map,j)=Node();j=j.WithControls(j.Arms.Select((id,i)=>Rule(j,i,i==0?JunctionPriority.Priority:JunctionPriority.Yield)));map=Put(map,j);var c=NetworkCompiler.Compile(map);Assert.That(c.ErrorCount,Is.Zero);var moves=j.Movements.ToDictionary(m=>m.Id);Assert.That(c.Snapshot.JunctionPrecedence.Any(p=>p.Reason=="Signs"),Is.True);foreach(var p in c.Snapshot.JunctionPrecedence.Where(p=>p.Reason=="Signs"))Assert.That(moves[p.Priority].From.RoadId,Is.EqualTo(j.Arms[0]));}
        [Test]
        public void EqualPriorityUsesRightHandOrOpposingLeftTurnWithoutSharedEntryEdges()
        {var (map,j)=Node();j=j.WithControls(j.Arms.Select((id,i)=>Rule(j,i,JunctionPriority.RightHand)));map=Put(map,j);var c=NetworkCompiler.Compile(map);Assert.That(c.ErrorCount,Is.Zero);Assert.That(c.Snapshot.JunctionPrecedence.Any(p=>p.Reason=="RightHand"||p.Reason=="OpposingLeftTurn"),Is.True);var moves=j.Movements.ToDictionary(m=>m.Id);Assert.That(c.Snapshot.JunctionPrecedence.All(p=>moves[p.Yielding].From.RoadId!=moves[p.Priority].From.RoadId),Is.True);}
        [Test]
        public void RoundaboutEntryYieldsToActualCirculationAndStopRemainsExplicit()
        {var (map,j)=Node(roundabout:true);j=j.WithControls(j.Arms.Select((id,i)=>Rule(j,i,i==0?JunctionPriority.Stop:JunctionPriority.Yield)));map=Put(map,j);var c=NetworkCompiler.Compile(map);Assert.That(c.ErrorCount,Is.Zero,c.Summary);Assert.That(c.Snapshot.JunctionControls.Any(x=>x.Priority==JunctionPriority.Stop),Is.True);Assert.That(c.Snapshot.JunctionPrecedence.Any(p=>p.Reason=="CirculatingLane"&&p.PriorityIsLane),Is.True);}
        [Test]
        public void GeometryRebuildPreservesControlIdentityAndManualSetback()
        {var (map,j)=Node();var rule=Rule(j,0,JunctionPriority.Stop,setback:0.1,offset:2);j=j.WithControls(new[]{rule});map=Put(map,j);var plan=JunctionEditing.Rebuild(map,j,j.Settings.WithGlobal(yaw:5));var next=plan.Apply(map,map.Revision+1);var node=(Junction)next.Entities[j.Id];var control=node.Controls.Single();Assert.That(control,Is.SameAs(rule));var line=JunctionTraffic.Resolve(next).Single(c=>c.Rule?.Id==rule.Id);Assert.That(line.StopStation,Is.EqualTo(0.1).Within(1e-8));Assert.That(line.Point.X,Is.Not.EqualTo(JunctionTraffic.Resolve(map).Single(c=>c.Rule?.Id==rule.Id).Point.X));}
        [Test]
        public void MissingOrOutgoingControlledLaneIsRejectedAtomically()
        {var (map,j)=Node();var road=(Road)map.Entities[j.Arms[0]];var lane=road.Lanes.First(l=>l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment);string json=MapJson.Serialize(map);Assert.Throws<ArgumentException>(()=>Put(map,j.WithControls(new[]{Rule(j,0,JunctionPriority.Stop,lane.Id)})));Assert.That(MapJson.Serialize(map),Is.EqualTo(json));Assert.Throws<ArgumentException>(()=>j.WithControls(new[]{Rule(j,0,JunctionPriority.Stop),Rule(j,0,JunctionPriority.Yield)}));}
        [Test]
        public void SignsAndStopLinesSurviveSaveUndoAndRedo()
        {var (map,j)=Node();var next=j.WithControls(new[]{Rule(j,0,JunctionPriority.Stop,setback:0.1)});var history=new EditHistory(map);history.Execute("Controls",new[]{EntityEdit.Update(next)},map.Revision);var fingerprint=NetworkCompiler.Compile(history.Document).Snapshot.Fingerprint;history.Undo();Assert.That(((Junction)history.Document.Entities[j.Id]).Controls,Is.Empty);history.Redo();var restored=MapJson.Deserialize(MapJson.Serialize(history.Document));Assert.That(NetworkCompiler.Compile(restored).Snapshot.Fingerprint,Is.EqualTo(fingerprint));Assert.That(((Junction)restored.Entities[j.Id]).Controls.Single().StopSetback,Is.EqualTo(0.1));}
        [Test]
        public void MovingOnlyTheSignDoesNotChangeCompiledFingerprint()
        {var (map,j)=Node();var a=Rule(j,0,JunctionPriority.Yield,offset:1);var b=new JunctionControl(a.Id,a.Approach,a.Lane,a.Priority,a.StopSetback,4);var first=NetworkCompiler.Compile(Put(map,j.WithControls(new[]{a}))).Snapshot;var second=NetworkCompiler.Compile(Put(map,j.WithControls(new[]{b}))).Snapshot;Assert.That(second.Fingerprint,Is.EqualTo(first.Fingerprint));Assert.That(second.JunctionControls.Single(c=>c.Rule?.Id==a.Id).SignPoint,Is.Not.EqualTo(first.JunctionControls.Single(c=>c.Rule?.Id==a.Id).SignPoint));}
        [Test]
        public void BlankEndSignSurvivesMigrationAnchorRemapAndChangesNoSpeedScope()
        {var p=RoadProfiles.Create(0).Instantiate();var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"End",AlignmentSegment.Line(default,new WorldPoint(100,0,0)),p.Lanes,0,0));var shown=new SpeedLimit(EntityId.New(),road.Id,null,20,new MeasuredValue(30/3.6,DataStatus.Manual),SpeedRuleKind.End,LaneDirection.AlongAlignment);var blank=new SpeedLimit(shown.Id,road.Id,null,20,shown.MetresPerSecond,shown.Kind,shown.Direction,showNumber:false);var map=MapDocument.Create("Blank").WithEntities(new MapEntity[]{road,shown},1);Assert.That(NetworkCompiler.Compile(map).Snapshot.Fingerprint,Is.EqualTo(NetworkCompiler.Compile(map.WithEntities(new MapEntity[]{road,blank},2)).Snapshot.Fingerprint));Assert.That(blank.WithAnchor(road.Id,null,30).ShowNumber,Is.False);Assert.That(((SpeedLimit)MapJson.Deserialize(MapJson.Serialize(map.WithEntities(new MapEntity[]{road,blank},2))).Entities[blank.Id]).ShowNumber,Is.False);}
        [Test]
        public void V14FixtureMigratesWithoutInventingPriorityOrRebuildingRoads()
        {var text=System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"TrafficSim/Tests/Fixtures/map-v14.json"));var map=MapJson.Deserialize(text);Assert.That(map.Entities.Values.OfType<SpeedLimit>().Count(),Is.EqualTo(2));Assert.That(map.Entities.Values.OfType<SpeedLimit>().All(r=>r.ShowNumber),Is.True);Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));}
        [Test]
        public void NonOppositePriorityInputsCanRepresentABendingPriorityRoad()
        {var (map,j)=Node();j=j.WithControls(j.Arms.Select((id,i)=>Rule(j,i,i==1?JunctionPriority.Yield:JunctionPriority.Priority)));map=Put(map,j);var result=NetworkCompiler.Compile(map);Assert.That(result.ErrorCount,Is.Zero);Assert.That(result.Snapshot.JunctionPrecedence.Any(p=>p.Reason=="RightHand"),Is.True);Assert.That(result.Issues.Any(i=>i.Code=="ConflictingPrioritySigns"),Is.False);}
        [Test]
        public void NewRoundaboutDefaultsToYieldWithoutOverwritingCustomInputRules()
        {var (map,j)=Node(roundabout:true);Assert.That(j.Controls.Count,Is.EqualTo(j.Arms.Count));Assert.That(j.Controls.All(c=>c.Priority==JunctionPriority.Yield&&!c.Lane.HasValue),Is.True);var old=j.Controls[0];var custom=new JunctionControl(old.Id,old.Approach,null,JunctionPriority.Stop);j=j.WithControls(j.Controls.Select(c=>c.Id==old.Id?custom:c));map=Put(map,j);var next=JunctionEditing.Rebuild(map,j,j.Settings).Apply(map,map.Revision+1);Assert.That(((Junction)next.Entities[j.Id]).Controls.Single(c=>c.Id==old.Id).Priority,Is.EqualTo(JunctionPriority.Stop));}
        [Test]
        public void ExplicitUnspecifiedRoundaboutInputIsPreservedWhenRegenerating()
        {var (map,j)=Node(roundabout:true);var old=j.Controls[0];var none=new JunctionControl(old.Id,old.Approach,null,JunctionPriority.Unspecified);j=j.WithControls(j.Controls.Select(c=>c.Id==old.Id?none:c));map=Put(map,j);var next=JunctionEditing.Rebuild(map,j,j.Settings).Apply(map,map.Revision+1);Assert.That(((Junction)next.Entities[j.Id]).Controls.Single(c=>c.Id==old.Id).Priority,Is.EqualTo(JunctionPriority.Unspecified));}
        [Test]
        public void RenderingCanDisposeAfterUnityHasAlreadyDestroyedItsSceneObjects()
        {
            var (map,j)=Node();j=j.WithControls(new[]{Rule(j,0,JunctionPriority.Stop)});map=Put(map,j);var root=new UnityEngine.GameObject("Owned rendering lifecycle");var cameraObject=new UnityEngine.GameObject("Lifecycle camera");var camera=cameraObject.AddComponent<UnityEngine.Camera>();camera.orthographic=true;var material=new UnityEngine.Material(UnityEngine.Shader.Find("TrafficSim/Road"));TrafficSim.Rendering.RoadRenderWorld world=null;
            try{world=new TrafficSim.Rendering.RoadRenderWorld(root.transform,new TrafficSim.UnityAdapters.WorldFrame(),new TrafficSim.UnityAdapters.WorldPicker(),camera,material,material,material);world.Synchronize(map,j.Id);UnityEngine.Object.DestroyImmediate(root);Assert.DoesNotThrow(()=>world.Dispose());Assert.DoesNotThrow(()=>world.Dispose());}
            finally{world?.Dispose();if(root)UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraObject);UnityEngine.Object.DestroyImmediate(material);}
        }
    }
}
