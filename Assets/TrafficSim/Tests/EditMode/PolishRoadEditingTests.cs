using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class PolishRoadEditingTests
    {
        private static Road Make(int profile,double start=0,double end=100,double z=0)
        {
            var p=RoadProfiles.Create(profile,withShoulders:false).Instantiate();
            var road=RoadAuthoring.Segment(EntityId.New(),"Test",AlignmentSegment.Line(new WorldPoint(start,0,z),new WorldPoint(end,0,z)),p.Lanes,0,0);
            return RoadProfiles.RepairRelations(p,Math.Abs(end-start)).Apply(road);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)]
        public void RoadsideChoiceKeepsTrafficIdsAndRoundTrips(int option)
        {
            var original=Make(0);var profile=RoadProfiles.WithRoadside(RoadProfileDefinition.FromRoad(original),true,option);
            var road=profile.Apply(original);var geometry=RoadGeometry.Build(road);
            Assert.That(road.Lanes.Skip(1).Select(l=>l.Id),Is.EqualTo(original.Lanes.Select(l=>l.Id)));
            Assert.That(geometry.Vertices.Any(v=>v.Roadside.HasValue),Is.True);
            var map=new MapDocument(EntityId.New(),"Roadside",new MapCoordinates(),new[]{road});
            Assert.That(MapJson.Serialize(MapJson.Deserialize(MapJson.Serialize(map))),Is.EqualTo(MapJson.Serialize(map)));
            Assert.That(RoadAuthoring.WithParameters(road,4,0).Lanes[0].WidthMetres.Value,Is.EqualTo(road.Lanes[0].WidthMetres.Value));
        }
        [Test]
        public void PolishCentreLineIsWhiteDoubleSolid()
        {
            var road=Make(0);Assert.That(road.Lanes[0].RightMarking,Is.EqualTo(BoundaryMarking.DoubleSolid));
            Assert.That(RoadGeometry.Build(road).Vertices.Any(v=>v.Yellow),Is.False);
        }
        [TestCase(40)][TestCase(400)]
        public void MergeTaperKeepsItsMetreLengthAndRelationWhenRoadLengthChanges(double length)
        {
            var road=Make(10,0,length);var lane=road.Lanes.Last();
            Assert.That(lane.WidthAt(length-18,length),Is.EqualTo(3.5));Assert.That(lane.WidthAt(length-3,length),Is.Zero);
            Assert.That(lane.WidthAt(length-10.5,length),Is.EqualTo(1.75).Within(1e-9));
            var merge=road.LaneRelations.Single(r=>r.Kind==LaneRelationKind.Merge);
            Assert.That((merge.End-merge.Start)*length,Is.EqualTo(15).Within(1e-8));
            Assert.DoesNotThrow(()=>RoadGeometry.Build(road));
        }
        [Test]
        public void SameWidthSocketsConnectAllFourAndSingleLaneCanChooseAnySocket()
        {
            var first=Make(4);var second=Make(4,100,200);
            var graph=new RoadPorts(new[]{first,second});
            Assert.That(graph.Ports.Count(p=>p.State==PortState.Connected),Is.EqualTo(8));
            var single=RoadProfiles.Create(1).Lanes;var ports=graph.Ports.Where(p=>p.Endpoint.RoadId==first.Id&&p.Exit).ToArray();
            foreach(var port in ports)
            {
                var axis=LanePortPlacement.AxisForPort(port.Point,new Vector3d(1,0,0),false,LaneDirection.AlongAlignment,single,true,targetAxisPoint:new WorldPoint(100,0,0));
                Assert.That(Vector3d.Between(axis,port.Point).Length,Is.LessThan(1e-9));
            }
        }
        [Test]
        public void OpenWrongDirectionAndDifferentHeightAreDistinct()
        {
            var first=Make(1);var wrong=Make(1,200,100);
            var graph=new RoadPorts(new[]{first,wrong});
            Assert.That(graph.Ports.Count(p=>p.State==PortState.WrongDirection),Is.EqualTo(2));
            Assert.That(graph.Ports.Count(p=>p.State==PortState.Open),Is.EqualTo(2));
            var raised=Make(1,100,200).With(elevation:ElevationProfile.Constant(8));
            Assert.That(new RoadPorts(new[]{first,raised}).Ports.All(p=>p.State==PortState.Open),Is.True);
        }
        [Test]
        public void ReanchoringCurveKeepsPhysicalEndSectionsAndTangentDirections()
        {
            var p=RoadProfiles.Create(0);var road=p.Apply(RoadAuthoring.Segment(EntityId.New(),"Curve",AlignmentSegment.Bezier(new WorldPoint(0,0,0),new WorldPoint(30,0,0),new WorldPoint(70,0,40),new WorldPoint(100,0,40)),p.Lanes,0,0));
            var changed=road.With(anchor:CrossSectionAnchor.LeftEdge,lateralOffset:0);
            changed=RoadProfiles.PreserveEndpointPositions(road,changed);
            var before=RoadGeometry.Build(road);var after=RoadGeometry.Build(changed);
            foreach(var parameter in new[]{0.0,1.0})
            {
                var a=before.Axis.PointAt(parameter);var b=after.Axis.PointAt(parameter);
                var tangent=before.Axis.AxisDerivative(parameter).Normalized;var right=new Vector3d(tangent.Z,0,-tangent.X).Normalized;
                var oldSection=RoadCrossSection.At(road,parameter*before.Axis.Length,before.Axis.Length);var newSection=RoadCrossSection.At(changed,parameter*after.Axis.Length,after.Axis.Length);
                Assert.That(Vector3d.Between((right*oldSection.Boundaries[0]).AddTo(a),(right*newSection.Boundaries[0]).AddTo(b)).Length,Is.LessThan(1e-7));
                Assert.That(Vector3d.Dot(tangent,after.Axis.AxisDerivative(parameter).Normalized),Is.EqualTo(1).Within(1e-7));
            }
        }
    }
}
