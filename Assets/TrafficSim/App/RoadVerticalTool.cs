using System;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Geometry;
using TrafficSim.Network;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        public double ProfileGradeLimit { get; private set; }=0.12;
        public void SetProfileGradeLimit(double value)
        {if(double.IsNaN(value)||double.IsInfinity(value)||value<0.001||value>1)throw new ArgumentException("Limit spadku: 0,1–100%.");ProfileGradeLimit=value;}
        public Road ElevationRoad=>Mode==RoadToolMode.Select&&SelectedRoads.Count==1&&JunctionRules.Owner(app.Document,SelectedRoads[0].Id)==null?SelectedRoads[0]:null;
        public bool CreateElevationRamp(double from,double length,double start,double end,ElevationInterpolation interpolation=ElevationInterpolation.Smooth)
        {
            var road=ElevationRoad;if(road==null)return false;
            try
            {
                var plan=RoadVerticalEditing.CreateRamp(app.Document,road,from,length,start,end,ProfileGradeLimit,interpolation);
                if(!plan.IsCurrent(app.Document))throw new InvalidOperationException("Mapa zmieniła się. Ponów edycję najazdu.");
                var updates=plan.Upserts.OfType<Road>().ToArray();RoadVerticalEditing.ValidateJoins(app.Document,updates);RoadClearance.ValidateChanges(app.Document,updates);
                var edits=plan.Upserts.Select(e=>app.Document.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e)).ToArray();var id=plan.Selection[0];var updated=updates.Single(r=>r.Id==id);
                Cancel();app.History.Execute("Zmień profil najazdu",edits,app.Document.Revision);viewport.SelectRoads(new[]{id},id,AlignmentTable.Build(updated.Alignment,updated.Elevation).PointAt(updated.Alignment.Segments.Count/2.0),false);
                Status=$"Profil zmieniony; odcinki: {updates.Length}. Ctrl+Z cofa całość.";return true;
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
    }
}
