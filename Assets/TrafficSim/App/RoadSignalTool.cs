using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Commands;
using TrafficSim.Core;
using TrafficSim.Geometry;
using TrafficSim.Network;
using TrafficSim.UnityAdapters;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        private readonly HashSet<EntityId> signalSelection=new HashSet<EntityId>();
        public SignalHead PickedSignal=>viewport!=null&&viewport.SelectionHit?.Kind==PickKind.Signal&&app.Document.Entities.TryGetValue(viewport.SelectionHit.Value.TargetId,out var e)?e as SignalHead:null;
        public SignalHead[] SignalHeads=>app!=null&&app.History!=null?app.Document.Entities.Values.OfType<SignalHead>().OrderBy(h=>h.Id).ToArray():Array.Empty<SignalHead>();
        public SignalGroup[] SignalGroups=>app!=null&&app.History!=null?app.Document.Entities.Values.OfType<SignalGroup>().OrderBy(g=>g.Name,StringComparer.Ordinal).ThenBy(g=>g.Id).ToArray():Array.Empty<SignalGroup>();
        public IReadOnlyCollection<EntityId> SelectedSignals=>signalSelection;
        public void SelectSignals(IEnumerable<EntityId> ids){signalSelection.Clear();foreach(var id in ids)if(app.Document.Entities.TryGetValue(id,out var e)&&e is SignalHead)signalSelection.Add(id);}
        public string SignalLabel(SignalHead h)
        {
            if(h.Kind==SignalKind.Vehicle){var nodes=app.Document.Entities.Values.OfType<Junction>().OrderBy(j=>j.Id).ToArray();var node=nodes.Single(j=>j.Arms.Contains(h.Target));return $"Węzeł {Array.IndexOf(nodes,node)+1} · wlot {node.Arms.ToList().IndexOf(h.Target)+1}";}
            var c=(PedestrianCrossing)app.Document.Entities[h.Target];int road=Array.FindIndex(app.Document.Entities.Values.OfType<Road>().OrderBy(r=>r.Id).ToArray(),r=>r.Id==c.RoadId)+1;return $"Droga {road} · piesi {c.Station:0.#} m · etap {h.Stage+1}";
        }
        public void AddSignal(SignalKind kind,EntityId target,int stage=0)
        {
            var existing=SignalHeads.SingleOrDefault(h=>h.Kind==kind&&h.Target==target&&h.Stage==stage);var head=existing??new SignalHead(EntityId.New(),kind,target,stage);
            if(existing==null&&!PublishSignals("Dodaj sygnalizator",new[]{head}))return;
            var data=TrafficSignals.Resolve(app.Document).SingleOrDefault(s=>s.Head.Id==head.Id);if(data==null)return;var point=data.Boards[0];viewport.SelectHit(new PickHit(data.Owner,null,PickKind.Signal,point,head.Id),point,false);SelectSignals(new[]{head.Id});Status="Dodano lub wybrano światła. Kolor zmieniasz ręcznie w panelu sygnalizacji.";
        }
        private bool PublishSignals(string name,IEnumerable<MapEntity> values,IEnumerable<EntityId> deletes=null)
        {
            try{var edits=(deletes??Array.Empty<EntityId>()).Select(EntityEdit.Delete).Concat(values.Select(e=>app.Document.Entities.ContainsKey(e.Id)?EntityEdit.Update(e):EntityEdit.Create(e))).ToArray();if(edits.Length==0)return false;Cancel();app.History.Execute(name,edits,app.Document.Revision);Status=name+". Ctrl+Z cofa całość.";return true;}
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public EntityId? CreateSignalGroup(IEnumerable<EntityId> ids,string name)
        {
            var heads=SignalHeads.Where(h=>ids.Contains(h.Id)).ToArray();if(heads.Length==0||heads.Select(h=>h.Kind).Distinct().Count()!=1){Status="Wybierz światła jednego rodzaju: pojazdy albo piesi.";return null;}
            try{var group=new SignalGroup(EntityId.New(),name,heads[0].Kind);return PublishSignals("Utwórz grupę świateł",heads.Select(h=>h.With(group.Id,h.Aspect)).Cast<MapEntity>().Append(group))?group.Id:(EntityId?)null;}catch(ArgumentException e){Status=e.Message;return null;}
        }
        public bool AssignSignalGroup(IEnumerable<EntityId> ids,EntityId? group)
        {
            var heads=SignalHeads.Where(h=>ids.Contains(h.Id)).ToArray();return PublishSignals("Przypisz światła do grupy",heads.Select(h=>h.With(group,h.Group.HasValue?SignalGroups.Single(g=>g.Id==h.Group).Aspect:h.Aspect)));
        }
        public bool SetSignalAspect(IEnumerable<EntityId> ids,EntityId? group,SignalAspect aspect)
        {
            try
            {
                var values=new Dictionary<EntityId,MapEntity>();if(group.HasValue){var g=SignalGroups.Single(g=>g.Id==group);values[g.Id]=g.With(aspect);}
                else foreach(var h in SignalHeads.Where(h=>ids.Contains(h.Id))){if(h.Group.HasValue){var g=SignalGroups.Single(g=>g.Id==h.Group);values[g.Id]=g.With(aspect);}else values[h.Id]=h.With(null,aspect);}
                return PublishSignals("Ustaw ręcznie kolor świateł",values.Values);
            }
            catch(Exception e)when(e is ArgumentException||e is InvalidOperationException){Status=e.Message;return false;}
        }
        public void RemoveSignalGroup(EntityId id)
        {var g=SignalGroups.SingleOrDefault(g=>g.Id==id);if(g!=null)PublishSignals("Usuń grupę i zachowaj kolory",SignalHeads.Where(h=>h.Group==id).Select(h=>h.With(null,g.Aspect)),new[]{id});}
        public void RemoveSignals(IEnumerable<EntityId> ids)
        {var found=SignalHeads.Where(h=>ids.Contains(h.Id)).Select(h=>h.Id).ToArray();if(PublishSignals("Usuń sygnalizatory",Array.Empty<MapEntity>(),found))signalSelection.ExceptWith(found);}
    }
}
