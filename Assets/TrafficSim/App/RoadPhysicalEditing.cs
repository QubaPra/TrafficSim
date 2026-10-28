using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Network;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        public RoadPhysicalProfile NewPhysicalProfile { get; private set; }=RoadPhysicalProfile.Default;
        public IReadOnlyList<Road> PhysicalTargets=>app==null||Mode!=RoadToolMode.Select?Array.Empty<Road>():viewport.SelectedRoadIds.Where(app.Document.Entities.ContainsKey).SelectMany(id=>app.Document.Entities[id] is Road road?new[]{road}:app.Document.Entities[id] is Junction j?j.OwnedRoads.Select(r=>(Road)app.Document.Entities[r]):Array.Empty<Road>()).GroupBy(r=>r.Id).Select(g=>g.First()).ToArray();
        public void SetNewPhysicalProfile(RoadPhysicalProfile physical)
        {NewPhysicalProfile=physical??throw new ArgumentNullException(nameof(physical));profileRevision++;previousPoint=null;}
        public bool SetRoadPhysicalSettings(double? thickness=null,double? clearance=null)
        {
            try
            {
                var targets=PhysicalTargets;
                if(Mode!=RoadToolMode.Select){SetNewPhysicalProfile(NewPhysicalProfile.With(thickness,clearance));Status="Parametry pomostu i prześwitu ustawione dla nowych dróg.";return true;}
                if(targets.Count==0){Status="Zaznacz drogę lub węzeł.";return false;}
                var updates=targets.Select(r=>r.With(physical:r.Physical.With(thickness,clearance))).Where(r=>!r.Physical.Equals(((Road)app.Document.Entities[r.Id]).Physical)).ToArray();if(updates.Length==0)return true;
                RoadClearance.ValidateChanges(app.Document,updates);Cancel();app.History.Execute("Zmień pomost i wymaganą wolną wysokość",updates.Select(EntityEdit.Update),app.Document.Revision);Status="Parametry fizyczne zmienione. Ctrl+Z cofa całą grupę.";return true;
            }
            catch(ArgumentException e){Status=e.Message;return false;}
        }
    }
}
