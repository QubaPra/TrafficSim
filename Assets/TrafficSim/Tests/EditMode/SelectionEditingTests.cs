using System;
using System.Linq;
using NUnit.Framework;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.Commands;
using TrafficSim.Persistence;

namespace TrafficSim.Tests
{
    public sealed class SelectionEditingTests
    {
        private static Road Road(double x=0)=>RoadAuthoring.Segment(EntityId.New(),"Selection",AlignmentSegment.Line(new WorldPoint(x,0,0),new WorldPoint(x+100,0,0)),RoadProfiles.Create(1,withShoulders:false).Instantiate().Lanes,0,0);
        [Test]
        public void ReplacementSelectionHasUndoRedoWithoutEditingMapOrRevision()
        {
            var a=Road();var b=Road(100);var c=Road(200);var map=new MapDocument(EntityId.New(),"Select",new MapCoordinates(),new[]{a,b,c});var history=new EditHistory(map);
            string before=MapJson.Serialize(map);
            history.Select(new[]{a.Id});history.Select(new[]{b.Id,c.Id});
            Assert.That(history.Selection.Roads,Is.EquivalentTo(new[]{b.Id,c.Id}));
            history.Undo();Assert.That(history.Selection.Roads,Is.EquivalentTo(new[]{a.Id}));
            history.Redo();Assert.That(history.Selection.Roads,Is.EquivalentTo(new[]{b.Id,c.Id}));
            Assert.That(MapJson.Serialize(history.Document),Is.EqualTo(before));Assert.That(history.Document,Is.SameAs(map));
        }
        [Test]
        public void SelectionAndDataEditsShareOneChronologicalHistory()
        {
            var a=Road();var b=Road(100);var map=new MapDocument(EntityId.New(),"Timeline",new MapCoordinates(),new[]{a,b});var history=new EditHistory(map);
            history.Select(new[]{a.Id});history.Execute("Width",new[]{EntityEdit.Update(a.With(lanes:a.Lanes.Select(l=>l.WithWidth(5))))},0);history.Select(new[]{b.Id});
            history.Undo();Assert.That(history.Selection.Active,Is.EqualTo(a.Id));Assert.That(((Road)history.Document.Entities[a.Id]).Lanes[0].WidthMetres.Value,Is.EqualTo(5));
            history.Undo();Assert.That(history.Selection.Active,Is.EqualTo(a.Id));Assert.That(((Road)history.Document.Entities[a.Id]).Lanes[0].WidthMetres.Value,Is.EqualTo(3.5));
            history.Undo();Assert.That(history.Selection.Roads,Is.Empty);
            history.Redo();history.Redo();history.Redo();Assert.That(history.Selection.Active,Is.EqualTo(b.Id));
        }
        [Test]
        public void AutomaticSelectionAfterCreationBelongsToTheCreationUndoStep()
        {
            var history=new EditHistory(MapDocument.Create("Create"));var a=Road();
            history.Execute("Create",new[]{EntityEdit.Create(a)},0);history.Select(new[]{a.Id},record:false);
            history.Undo();Assert.That(history.Document.Entities,Is.Empty);Assert.That(history.Selection.Roads,Is.Empty);
            history.Redo();Assert.That(history.Selection.Active,Is.EqualTo(a.Id));
        }
        [Test]
        public void BatchRepairUsesBothUpdatedEndsInsteadOfDroppingAValidConnection()
        {
            Lane Cars(Lane l,VehicleAccess mask)=>new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,mask,l.RightMarking,l.Turns,l.WidthProfile,l.Carriageway);
            var a=Road();a=a.With(lanes:a.Lanes.Select(l=>Cars(l,VehicleAccess.Cars)));var b=Road(100);b=b.With(lanes:b.Lanes.Select(l=>Cars(l,VehicleAccess.Cars)));
            var connection=new LaneConnection(EntityId.New(),new LaneEndpoint(a.Id,a.Lanes[0].Id,RoadEnd.End),new LaneEndpoint(b.Id,b.Lanes[0].Id,RoadEnd.Start));
            var map=new MapDocument(EntityId.New(),"Batch",new MapCoordinates(),new MapEntity[]{a,b,connection});
            var profiles=new[]{a,b}.ToDictionary(r=>r.Id,r=>new RoadProfileDefinition("Bus",r.Lanes.Select(l=>Cars(l,VehicleAccess.Buses))));
            var plan=new RoadProfileBatchEdit(map,profiles);Assert.That(plan.DeleteIds,Is.Empty);
            var history=new EditHistory(map);history.Select(new[]{a.Id,b.Id});history.Execute("Bus group",plan.Updated.Select(EntityEdit.Update),0);
            Assert.That(history.Document.Entities.ContainsKey(connection.Id),Is.True);history.Undo();Assert.That(history.Selection.Roads.Count,Is.EqualTo(2));
        }
        [Test]
        public void GroupLevelEditNeverReplacesAnotherSelectedRoadWithAnApproach()
        {
            var a=Road();var b=Road(100);var c=Road(200);var map=new MapDocument(EntityId.New(),"Levels",new MapCoordinates(),new[]{a,b,c});
            var changes=RoadElevationEditing.SetLevels(map,new[]{a,b},8).ToDictionary(r=>r.Id);
            double Y(Road r,double t)=>AlignmentTable.Build(r.Alignment,r.Elevation).PointAt(t).Y;
            Assert.That(Y(changes[a.Id],0),Is.EqualTo(8));Assert.That(Y(changes[a.Id],1),Is.EqualTo(8));
            Assert.That(Y(changes[b.Id],0),Is.EqualTo(8));Assert.That(Y(changes[b.Id],1),Is.EqualTo(8));
            Assert.That(Y(changes[c.Id],0),Is.EqualTo(8));Assert.That(Y(changes[c.Id],1),Is.EqualTo(0));
        }
        [Test]
        public void FreeformSelectionHandlesConcavityAndRoadCrossingWithoutInteriorVertices()
        {
            var square=new[]{new Point2d(0,0),new Point2d(10,0),new Point2d(10,10),new Point2d(0,10)};
            Assert.That(LassoGeometry.IntersectsTriangle(square,new Point2d(-100,5),new Point2d(100,5),new Point2d(0,100)),Is.True);
            var concave=new[]{new Point2d(0,0),new Point2d(10,0),new Point2d(10,3),new Point2d(3,3),new Point2d(3,7),new Point2d(10,7),new Point2d(10,10),new Point2d(0,10)};
            Assert.That(LassoGeometry.IntersectsTriangle(concave,new Point2d(5,4),new Point2d(8,4),new Point2d(5,6)),Is.False);
            Assert.That(LassoGeometry.IntersectsTriangle(square,new Point2d(50,50),new Point2d(60,60),new Point2d(70,70)),Is.False);
        }
    }
}
