using System;
using System.Collections.Generic;
using System.Linq;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public sealed class JunctionEditPlan
    {
        public MapDocument Source { get; }
        public Junction Junction { get; }
        public IReadOnlyList<MapEntity> Upserts { get; }
        public IReadOnlyList<EntityId> Deletes { get; }
        public IReadOnlyDictionary<EntityId,JunctionGeometry> Geometries { get; }
        public IReadOnlyList<RoadStationRemap> Remapping { get; }
        public string Summary { get; }
        internal JunctionEditPlan(MapDocument source,Junction junction,IEnumerable<MapEntity> upserts,IEnumerable<EntityId> deletes,string summary,Dictionary<EntityId,JunctionGeometry> geometries,IEnumerable<RoadStationRemap> remapping=null)
        {Source=source;Junction=junction;Remapping=Array.AsReadOnly((remapping??Array.Empty<RoadStationRemap>()).ToArray());var values=upserts.ToList();foreach(var crossing in PedestrianCrossings.Remap(source,Remapping,values.OfType<PedestrianCrossing>().Select(c=>c.Id).ToHashSet()))if(!values.Any(e=>e.Id==crossing.Id))values.Add(crossing);foreach(var boundary in TrafficBoundaries.Remap(source,Remapping,values))values.Add(boundary);values.AddRange(RoadSign.Remap(source,Remapping,values));Upserts=Array.AsReadOnly(values.OrderBy(e=>e.Id).ToArray());Deletes=TrafficBoundaries.DependentDeletes(source,TrafficSignals.DependentDeletes(source,deletes),values);Summary=summary;Geometries=new System.Collections.ObjectModel.ReadOnlyDictionary<EntityId,JunctionGeometry>(geometries);}
        public MapDocument Apply(MapDocument source,long revision)
        {if(!ReferenceEquals(source,Source))throw new InvalidOperationException("Mapa zmieniła się. Ponów edycję węzła.");var ids=Upserts.Select(e=>e.Id).ToHashSet();return source.WithEntities(source.Entities.Values.Where(e=>!Deletes.Contains(e.Id)&&!ids.Contains(e.Id)).Concat(Upserts),revision);}
    }
    /// <summary>Regenerates junctions and their local attachment graph as one immutable authoring transaction.</summary>
    public static class JunctionEditing
    {
        public static JunctionEditPlan SetRoundaboutShape(MapDocument map,Junction source,RoundaboutShape shape)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");var parameters=source.Settings.Roundabout.With(shape:shape);var settings=source.Settings.WithRoundabout(parameters);
            try{return Rebuild(map,source,settings);}
            catch(ArgumentException)
            {
                double reach=Math.Max(parameters.OuterRadius+12,2.1*parameters.OuterRadius);var approaches=new List<JunctionApproach>();double yaw=settings.YawDegrees*Math.PI/180;
                for(int i=0;i<source.Arms.Count;i++)
                {var a=settings.Approaches[i];var d=Vector3d.Between(source.Centre,settings.Start(source.Centre,i));double length=d.HorizontalLength;if(length<1)throw;var shift=d*(Math.Max(0,reach-length)/length);approaches.Add(a.With(offsetX:a.OffsetX+Math.Cos(yaw)*shift.X+Math.Sin(yaw)*shift.Z,offsetZ:a.OffsetZ-Math.Sin(yaw)*shift.X+Math.Cos(yaw)*shift.Z));}
                return Rebuild(map,source,settings.WithApproaches(approaches));
            }
        }
        public static JunctionEditPlan RotateTurbine(MapDocument map,Junction source,WorldPoint point)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");
            var r=source.Settings.Roundabout;var shape=r.Shape;
            if(shape.TurboArms==0)throw new ArgumentException("Rondo nie jest turbinowe.");
            double targetAngle=(Math.Atan2(point.Z-source.Centre.Z,point.X-source.Centre.X)*180/Math.PI+360)%360;
            double newRotation=((targetAngle-source.Settings.YawDegrees)%360+360)%360;
            return SetRoundaboutShape(map,source,shape.With(rotation:newRotation));
        }
        public static JunctionEditPlan SetTurbineArms(MapDocument map,Junction source,int arms)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");
            var r=source.Settings.Roundabout;var shape=r.Shape;
            if(arms!=0&&arms!=2&&arms!=4)throw new ArgumentException("Obsługiwane są 0, 2 lub 4 ramiona turbiny.");
            return SetRoundaboutShape(map,source,shape.With(turboArms:arms));
        }
        public static JunctionEditPlan SetTurbineSeparators(MapDocument map,Junction source,bool separators,JunctionIslandKind? kind=null)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");
            var r=source.Settings.Roundabout.With(turbineSeparators:separators,turbineSeparatorKind:kind);
            return Rebuild(map,source,source.Settings.WithRoundabout(r));
        }
        public static JunctionEditPlan SetRoundaboutControlMode(MapDocument map,Junction source,RoundaboutControlMode mode)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");
            var r=source.Settings.Roundabout.With(controlMode:mode);
            var updatedSettings=source.Settings.WithRoundabout(r);
            var plan=Rebuild(map,source,updatedSettings);
            var working=plan.Apply(map,map.Revision);
            var junction=plan.Junction;
            var upserts=new List<MapEntity>(plan.Upserts);
            var deletes=new HashSet<EntityId>(plan.Deletes);
            var existingHeads=map.Entities.Values.OfType<SignalHead>().Where(h=>h.Kind==SignalKind.Vehicle&&junction.Arms.Contains(h.Target)).ToList();

            if(mode==RoundaboutControlMode.Signals)
            {
                var group=existingHeads.Select(h=>h.Group.HasValue&&map.Entities.TryGetValue(h.Group.Value,out var g)?g as SignalGroup:null).FirstOrDefault(g=>g!=null)
                    ??map.Entities.Values.OfType<SignalGroup>().FirstOrDefault(g=>g.Kind==SignalKind.Vehicle&&g.Name.StartsWith("Sygnalizacja ronda"))
                    ??new SignalGroup(EntityId.New(),"Sygnalizacja ronda",SignalKind.Vehicle,SignalAspect.Green);
                if(!map.Entities.ContainsKey(group.Id)&&!upserts.Any(e=>e.Id==group.Id))upserts.Add(group);
                var roads=working.Entities.Values.OfType<Road>().ToDictionary(rd=>rd.Id);
                foreach(var armId in junction.Arms)
                {
                    if(!roads.TryGetValue(armId,out var road))continue;
                    bool hasIncoming=road.Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment);
                    if(!hasIncoming)continue;
                    var existingHead=existingHeads.FirstOrDefault(h=>h.Target==armId);
                    if(existingHead!=null)
                    {
                        if(existingHead.Group!=group.Id)
                        {
                            var updatedHead=existingHead.With(group.Id,existingHead.Aspect);
                            upserts.RemoveAll(e=>e.Id==updatedHead.Id);
                            upserts.Add(updatedHead);
                        }
                    }
                    else
                    {
                        var newHead=new SignalHead(EntityId.New(),SignalKind.Vehicle,armId,0,group.Id,SignalAspect.Green);
                        upserts.Add(newHead);
                    }
                }
            }
            else
            {
                foreach(var head in existingHeads)
                {
                    deletes.Add(head.Id);
                    upserts.RemoveAll(e=>e.Id==head.Id);
                    if(head.Group.HasValue)
                    {
                        var groupId=head.Group.Value;
                        bool usedElsewhere=map.Entities.Values.OfType<SignalHead>().Any(h=>h.Id!=head.Id&&!existingHeads.Any(eh=>eh.Id==h.Id)&&h.Group==groupId);
                        if(!usedElsewhere)
                        {
                            deletes.Add(groupId);
                            upserts.RemoveAll(e=>e.Id==groupId);
                        }
                    }
                }
                if(mode==RoundaboutControlMode.None)
                {
                    var rightHandControls=junction.Arms.Select(arm=>new JunctionControl(EntityId.New(),arm,null,JunctionPriority.RightHand)).ToArray();
                    var updatedJunction=junction.WithControls(rightHandControls);
                    upserts.RemoveAll(e=>e.Id==junction.Id);
                    upserts.Add(updatedJunction);
                    junction=updatedJunction;
                }
                else if(mode==RoundaboutControlMode.Signs)
                {
                    var roads=working.Entities.Values.OfType<Road>().ToDictionary(rd=>rd.Id);
                    var yieldControls=junction.Arms.Where(arm=>roads.TryGetValue(arm,out var rd)&&rd.Lanes.Any(l=>l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment))
                        .Select(arm=>junction.Controls.FirstOrDefault(c=>c.Approach==arm)??new JunctionControl(EntityId.New(),arm,null,JunctionPriority.Yield))
                        .Select(c=>c.Priority!=JunctionPriority.Yield?new JunctionControl(c.Id,c.Approach,c.Lane,JunctionPriority.Yield,c.StopSetback,c.SignOffset):c)
                        .ToArray();
                    var updatedJunction=junction.WithControls(yieldControls);
                    upserts.RemoveAll(e=>e.Id==junction.Id);
                    upserts.Add(updatedJunction);
                    junction=updatedJunction;
                }
            }
            return new JunctionEditPlan(map,junction,upserts,deletes,$"Zmieniono organizację ruchu na rondzie: {mode}",plan.Geometries.ToDictionary(p=>p.Key,p=>p.Value),plan.Remapping);
        }
        public static JunctionEditPlan MoveRoundaboutShapePoint(MapDocument map,Junction source,int index,WorldPoint point)
        {
            if(source.Roundabout==null||index<0||index>=8)throw new ArgumentException("Wybierz uchwyt obwiedni ronda.");var r=source.Settings.Roundabout;var shape=r.Shape;double a=(source.Settings.YawDegrees+shape.Rotation)*Math.PI/180,theta=index*Math.PI/4;var d=Vector3d.Between(source.Centre,point);
            double x=(Math.Cos(a)*d.X+Math.Sin(a)*d.Z)/shape.AxisX,z=(-Math.Sin(a)*d.X+Math.Cos(a)*d.Z)/shape.AxisZ,target=(x*Math.Cos(theta)+z*Math.Sin(theta))/r.IslandRadius;
            try { return SetRoundaboutShape(map,source,shape.WithPoint(index,(6*target-shape.Radii[(index+7)%8]-shape.Radii[(index+1)%8])/4)); }
            catch(ArgumentException)
            {
                // Broad deformation rather than a sharp, concave local spike.
                double oldRadius=shape.Radial(theta).r, factor=target/oldRadius;
                double xScale=shape.AxisX*Math.Max(1,1+(factor-1)*Math.Abs(Math.Cos(theta)));
                double zScale=shape.AxisZ*Math.Max(1,1+(factor-1)*Math.Abs(Math.Sin(theta)));
                xScale=Math.Max(xScale,zScale/1.8);zScale=Math.Max(zScale,xScale/1.8);
                return SetRoundaboutShape(map,source,shape.With(x:xScale,z:zScale));
            }
        }
        public static JunctionEditPlan SetRoundaboutRingLane(MapDocument map,Junction source,EntityId id,int? lane)
        {
            if(source.Roundabout==null||source.Roundabout.Bypasses.Any(b=>b.Id==id))throw new ArgumentException("Wybierz lokalny wjazd lub wyjazd ronda.");
            var movement=source.Movements.Single(m=>m.Id==id);bool entry=source.Arms.Contains(movement.From.RoadId);var endpoint=entry?movement.To:movement.From;var road=(Road)map.Entities[endpoint.RoadId];
            if(lane.HasValue&&(lane.Value<0||lane.Value>=road.Lanes.Count))throw new ArgumentException("Nieznany pas obwiedni.");
            var next=lane.HasValue?new LaneEndpoint(road.Id,road.Lanes[lane.Value].Id,endpoint.End):endpoint;
            var changed=new JunctionMovement(movement.Id,entry?movement.From:next,entry?next:movement.To,movement.Turn,movement.Path,movement.Enabled,lane.HasValue,movement.ManualPath);
            var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements.Select(m=>m.Id==id?changed:m),source.Corners,source.Islands,source.Roundabout,source.Controls);
            return Rebuild(map,source,source.Settings,authoring:author);
        }
        public static JunctionEditPlan SetRoundaboutLaneChange(MapDocument map,Junction source,EntityId id,bool enabled)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");
            if(!source.Roundabout.LaneChanges.Any(c=>c.Id==id))throw new ArgumentException("Nieznana relacja pasów obwiedni.");
            var r=source.Roundabout;var layout=new RoundaboutLayout(r.CentralIsland,r.Apron,r.Sections,r.LaneChanges.Select(c=>c.Id==id?c.With(enabled:enabled):c),r.Bypasses,r.SplitterIslands,r.TurbineSeparators);
            var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements,source.Corners,source.Islands,layout,source.Controls);
            return Rebuild(map,source,source.Settings,authoring:author);
        }
        public static JunctionEditPlan SetRoundaboutBypass(MapDocument map,Junction source,EntityId fromApproach,bool remove=false)
        {
            if(source.Roundabout==null)throw new ArgumentException("Zaznacz rondo.");int index=source.Arms.ToList().IndexOf(fromApproach);if(index<0)throw new ArgumentException("Nieznany wlot.");
            var r=source.Roundabout;var values=r.Bypasses.Where(b=>b.FromApproach!=fromApproach).ToList();var settings=source.Settings;var previous=r.Bypasses.SingleOrDefault(b=>b.FromApproach==fromApproach);
            if(!remove)
            {
                var sorted=source.Arms.Select((id,i)=>(id,i,p:source.Settings.Start(source.Centre,i))).OrderBy(p=>Math.Atan2(p.p.Z-source.Centre.Z,p.p.X-source.Centre.X)).ToArray();int current=Array.FindIndex(sorted,p=>p.id==fromApproach);var to=sorted[(current+1)%sorted.Length];
                values.Add(previous??new RoundaboutBypass(EntityId.New(),fromApproach,to.id));double reach=source.Settings.Roundabout.OuterRadius*2.2+8;
                settings=settings.WithApproach(index,settings.Approaches[index].With(incoming:Math.Max(2,settings.Approaches[index].Incoming),distance:Math.Max(reach,settings.Approaches[index].Distance)));
                settings=settings.WithApproach(to.i,settings.Approaches[to.i].With(outgoing:Math.Max(2,settings.Approaches[to.i].Outgoing),distance:Math.Max(reach,settings.Approaches[to.i].Distance)));
            }
            else if(previous!=null)
            {
                settings=settings.WithApproach(index,settings.Approaches[index].With(incoming:Math.Min(settings.Roundabout.LaneCount,settings.Approaches[index].Incoming)));
                int target=source.Arms.ToList().IndexOf(previous.ToApproach);settings=settings.WithApproach(target,settings.Approaches[target].With(outgoing:Math.Min(settings.Roundabout.LaneCount,settings.Approaches[target].Outgoing)));
            }
            var layout=new RoundaboutLayout(r.CentralIsland,r.Apron,r.Sections,r.LaneChanges,values,r.SplitterIslands,r.TurbineSeparators);var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements,source.Corners,source.Islands,layout,source.Controls);
            return Rebuild(map,source,settings,authoring:author);
        }
        public static JunctionEditPlan AddApproach(MapDocument map,Junction source,JunctionApproach approach,bool spread=false)
        {
            var ids=source.Arms.Append(EntityId.New()).ToArray();
            if(!spread)return Rebuild(map,source,source.Settings.WithApproaches(source.Settings.Approaches.Append(approach)),ids);
            if(source.Roundabout!=null)
            {
                var round=source.Settings.Roundabout;ArgumentException failure=null;
                var approaches=source.Settings.Approaches.Append(approach).ToArray();
                try{return Rebuild(map,source,source.Settings.WithApproaches(approaches),ids);}catch(ArgumentException error){failure=error;}
                double Physical(JunctionApproach a)=>Math.Atan2(Math.Sin(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetZ,Math.Cos(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetX)*180/Math.PI;
                double firstAngle=Physical(approach);var order=approaches.Select((a,i)=>(a,i,angle:(Physical(a)-firstAngle+360)%360)).OrderBy(p=>p.angle).ToArray();
                var spaced=approaches.ToArray();
                for(int i=0;i<order.Length;i++)
                {
                    var a=order[i].a;double x=Math.Cos(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetX,z=Math.Sin(a.AngleDegrees*Math.PI/180)*a.Distance+a.OffsetZ;
                    spaced[order[i].i]=a.With(angle:firstAngle+i*360.0/order.Length,distance:Math.Sqrt(x*x+z*z),offsetX:0,offsetZ:0);
                }
                try{return Rebuild(map,source,source.Settings.WithApproaches(spaced),ids);}catch(ArgumentException error){failure=error;}
                for(int attempt=0;attempt<7;attempt++)
                {
                    double reach=round.OuterRadius+12;
                    try{return Rebuild(map,source,source.Settings.WithRoundabout(round).WithApproaches(spaced.Select(a=>a.With(distance:Math.Max(a.Distance,reach)))),ids);}
                    catch(ArgumentException error){failure=error;}
                    if(round.IslandRadius>=100)break;round=round.With(radius:Math.Min(100,round.IslandRadius*1.25));
                }
                throw new ArgumentException("Brak miejsca na dodatkowy wlot nawet po powiększeniu ronda. "+failure.Message,failure);
            }
            double distance=source.Roundabout==null?Math.Max(35,Math.Max(approach.Distance,source.Settings.Approaches.Max(a=>a.Distance))):Math.Max(approach.Distance,source.Settings.Approaches.Max(a=>a.Distance));ArgumentException last=null;
            while(true)
            {
                try{return Rebuild(map,source,source.Settings.WithApproaches(source.Settings.Approaches.Append(approach).Select(a=>a.With(distance:Math.Max(a.Distance,distance)))),ids);}
                catch(ArgumentException error){last=error;}
                if(distance>=200)throw new ArgumentException("Nie udało się dodać wlotu po rozsunięciu. "+last.Message,last);
                distance=Math.Min(200,distance*1.25);
            }
        }
        public static JunctionEditPlan RemoveApproach(MapDocument map,Junction source,int index)
        {
            if(index<0||index>=source.Arms.Count)throw new ArgumentOutOfRangeException(nameof(index));
            if(source.Arms.Count<=3)throw new ArgumentException("Skrzyżowanie wymaga co najmniej trzech wlotów.");
            return Rebuild(map,source,source.Settings.WithApproaches(source.Settings.Approaches.Where((_,i)=>i!=index)),source.Arms.Where((_,i)=>i!=index).ToArray());
        }
        public static JunctionEditPlan SetCorner(MapDocument map,Junction source,EntityId from,EntityId to,Point2d? first=null,Point2d? second=null,bool reset=false)
        {
            if(source.Roundabout!=null)throw new ArgumentException("Obwiednię ronda zmieniaj jej parametrami, a wloty lokalnymi torami.");
            var old=source.Corners.FirstOrDefault(c=>c.FromArm==from&&c.ToArm==to);var corners=source.Corners.Where(c=>c.FromArm!=from||c.ToArm!=to);
            if(!reset)corners=corners.Append(new JunctionCorner(from,to,first??old?.First??default,second??old?.Second??default));
            var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements,corners,source.Islands,source.Roundabout,source.Controls);
            return Rebuild(map,source,source.Settings,authoring:author);
        }
        private static JunctionSettings AccommodateNeighbours(JunctionSettings settings,WorldPoint centre,int selected)
        {
            int count=settings.Approaches.Count;var points=Enumerable.Range(0,count).Select(i=>settings.Portal(centre,i)).ToArray();var initial=points.ToArray();
            var normals=Enumerable.Range(0,count).Select(settings.Outward).ToArray();bool changed=false;
            for(int sweep=0;sweep<48;sweep++)
            {
                bool moved=false;
                for(int i=0;i<count;i++)for(int j=0;j<count;j++)if(i!=j)
                {
                    var a=settings.Approaches[j];var tangent=new Vector3d(normals[j].Z,0,-normals[j].X);double half=(a.Incoming+a.Outgoing)*a.LaneWidth/2;
                    double violation=new[]{-half-a.LeftShoulder,half+a.RightShoulder}.Max(side=>Vector3d.Dot(Vector3d.Between(points[i],(tangent*side).AddTo(points[j])),normals[i]));
                    if(violation<=1e-6)continue;
                    double distance=violation+.02;
                    if(i==selected)
                    {
                        double component=Vector3d.Dot(tangent,normals[i]);Vector3d shift;
                        if(Math.Abs(component)>.05)shift=tangent*(-distance/component);
                        else
                        {
                            double outward=Vector3d.Dot(normals[j],normals[i]);if(outward>=-.05)throw new ArgumentException("Wloty o tym kierunku nie mieszczą się obok siebie.");
                            shift=normals[j]*(-distance/outward);
                        }
                        points[j]=shift.AddTo(points[j]);
                    }
                    else points[i]=(normals[i]*distance).AddTo(points[i]);
                    moved=changed=true;
                }
                if(!moved)
                {
                    if(!changed)return settings;
                    double yaw=settings.YawDegrees*Math.PI/180,c=Math.Cos(yaw),sn=Math.Sin(yaw);
                    return settings.WithApproaches(settings.Approaches.Select((a,i)=>
                    {
                        var delta=Vector3d.Between(initial[i],points[i]);return a.With(offsetX:a.OffsetX+c*delta.X+sn*delta.Z,offsetZ:a.OffsetZ-sn*delta.X+c*delta.Z);
                    }));
                }
            }
            throw new ArgumentException("Nie można rozsunąć sąsiednich wlotów bez ich nakładania.");
        }
        private static JunctionEditPlan RebuildMovedApproach(MapDocument map,Junction source,int index,JunctionSettings settings,WorldPoint? centre=null)
        {
            var author=source.Roundabout==null&&settings.BoundaryDriven?new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements,Array.Empty<JunctionCorner>(),source.Islands,source.Roundabout,source.Controls):source;
            JunctionEditPlan Build(MapDocument document,JunctionSettings candidate)=>Rebuild(document,source,candidate,authoring:author,centre:centre);
            ArgumentException failure;
            try{return Build(map,settings);}catch(ArgumentException e){failure=e;}
            if(settings.BoundaryDriven&&source.Roundabout==null)
            {
                try
                {
                    var adjusted=AccommodateNeighbours(settings,centre??source.Centre,index);
                    if(!ReferenceEquals(adjusted,settings)){settings=adjusted;return Build(map,settings);}
                }
                catch(ArgumentException e){failure=e;}
            }
            var arm=source.Arms[index];
            var detached=map.Entities.Values.OfType<LaneConnection>().Where(c=>c.From.RoadId==arm&&c.From.End==RoadEnd.End||c.To.RoadId==arm&&c.To.End==RoadEnd.End).Select(c=>c.Id).ToHashSet();
            if(detached.Count==0)throw failure;
            var isolated=map.WithEntities(map.Entities.Values.Where(e=>!detached.Contains(e.Id)),map.Revision);
            var plan=Build(isolated,settings);
            return new JunctionEditPlan(map,plan.Junction,plan.Upserts,plan.Deletes.Concat(detached),plan.Summary+" Rozłączono niedopasowane zewnętrzne połączenia przesuwanego wlotu.",plan.Geometries.ToDictionary(p=>p.Key,p=>p.Value),plan.Remapping);
        }
        private static (JunctionSettings settings,WorldPoint centre) FitBoundaryRoundabout(WorldPoint centre,JunctionSettings settings,JunctionSettings previous=null,int selected=-1)
        {
            var r=settings.Roundabout;double rotation=(settings.YawDegrees+r.Shape.Rotation)*Math.PI/180,ca=Math.Cos(rotation),sa=Math.Sin(rotation);
            var portals=settings.Approaches.Select((a,i)=>settings.Portal(centre,i)).ToArray();var requested=selected>=0?portals[selected]:default;
            double setback=r.ApronWidth+r.LaneWidth*r.LaneCount+(r.FlushPorts?0:2.25);double mouthHalf=settings.Approaches.Max(a=>(a.Incoming+a.Outgoing)*a.LaneWidth/2);
            var oldCurve=new RoundaboutCurve(r.IslandRadius,r.Shape.With(rotation:0));var ox0=oldCurve.At(Math.PI,setback).point;var ox1=oldCurve.At(0,setback).point;var oz0=oldCurve.At(3*Math.PI/2,setback).point;var oz1=oldCurve.At(Math.PI/2,setback).point;
            double minX=ox0.X,maxX=ox1.X,minZ=oz0.Y,maxZ=oz1.Y;
            if(previous!=null)for(int i=0;i<portals.Length;i++)
            {
                var old=previous.Portal(centre,i);var delta=Vector3d.Between(old,portals[i]);double dx=ca*delta.X+sa*delta.Z,dz=-sa*delta.X+ca*delta.Z;
                var before=Vector3d.Between(centre,old);double px=ca*before.X+sa*before.Z,pz=-sa*before.X+ca*before.Z;
                if(px>1e-7||Math.Abs(px)<=1e-7&&dx>=0)maxX+=dx;else minX+=dx;
                if(pz>1e-7||Math.Abs(pz)<=1e-7&&dz>=0)maxZ+=dz;else minZ+=dz;
            }
            if(r.FlushPorts)
            {
                var left=oldCurve.Mouth(Math.PI,mouthHalf*2,setback).point;var right=oldCurve.Mouth(0,mouthHalf*2,setback).point;var bottom=oldCurve.Mouth(3*Math.PI/2,mouthHalf*2,setback).point;var top=oldCurve.Mouth(Math.PI/2,mouthHalf*2,setback).point;
                minX+=left.X-ox0.X;maxX+=right.X-ox1.X;minZ+=bottom.Y-oz0.Y;maxZ+=top.Y-oz1.Y;
            }
            double x=(minX+maxX)/2,z=(minZ+maxZ)/2,rx=(r.FlushPorts?Math.Sqrt((maxX-minX)*(maxX-minX)/4+mouthHalf*mouthHalf):(maxX-minX)/2)-setback,rz=(r.FlushPorts?Math.Sqrt((maxZ-minZ)*(maxZ-minZ)/4+mouthHalf*mouthHalf):(maxZ-minZ)/2)-setback;
            if(rx<.5||rz<.5)throw new ArgumentException("Wloty nachodzą na pasy obwiedni. Rozsuń je, aby pozostawić jezdnię wokół wyspy.");
            rx=Math.Max(rx,rz/6);rz=Math.Max(rz,rx/6);double low=Math.Max(rx,rz)/3,high=2*Math.Min(rx,rz);
            double radius=Math.Max(low,Math.Min(high,Math.Sqrt(rx*rz)));
            double oldBx=Enumerable.Range(0,8).Sum(i=>(r.Shape.Radii[i]-1)*Math.Cos(3*i*Math.PI/4))/4,oldBz=-Enumerable.Range(0,8).Sum(i=>(r.Shape.Radii[i]-1)*Math.Sin(3*i*Math.PI/4))/4;
            double bx=(oldBx*(ox1.X-ox0.X)/2+.08*(x-(ox0.X+ox1.X)/2))/Math.Max(1,(maxX-minX)/2),bz=(oldBz*(oz1.Y-oz0.Y)/2+.08*(z-(oz0.Y+oz1.Y)/2))/Math.Max(1,(maxZ-minZ)/2);
            double magnitude=Math.Sqrt(bx*bx+bz*bz);if(magnitude>.04){bx*=.04/magnitude;bz*=.04/magnitude;}if(Math.Abs(bx)<1e-7)bx=0;if(Math.Abs(bz)<1e-7)bz=0;
            double sx=Math.Max(.5,Math.Min(3,rx/radius)),sz=Math.Max(.5,Math.Min(3,rz/radius));if(Math.Abs(sx-1)<1e-8)sx=1;if(Math.Abs(sz-1)<1e-8)sz=1;
            var shape=new RoundaboutShape(sx,sz,r.Shape.Rotation,Enumerable.Range(0,8).Select(i=>1+bx*Math.Cos(3*i*Math.PI/4)-bz*Math.Sin(3*i*Math.PI/4)),r.Shape.Squareness,r.Shape.TurboArms,r.Shape.TurboStep);
            x-=rx*(shape.Radial(0).r-shape.Radial(Math.PI).r)/2;z-=rz*(shape.Radial(Math.PI/2).r-shape.Radial(3*Math.PI/2).r)/2;
            var round=r.With(radius:radius,shape:shape,automatic:true,access:VehicleAccess.All);
            var nextCentre=new WorldPoint(centre.X+ca*x-sa*z,centre.Y,centre.Z+sa*x+ca*z);double yaw=settings.YawDegrees*Math.PI/180,c=Math.Cos(yaw),sn=Math.Sin(yaw);
            var curve=new RoundaboutCurve(radius,shape,settings.YawDegrees);double envelope=round.ApronWidth+round.LaneWidth*round.LaneCount+2.25;
            var approaches=settings.Approaches.Select((a,i)=>
            {
                var d=Vector3d.Between(nextCentre,portals[i]);double px=c*d.X+sn*d.Z,pz=-sn*d.X+c*d.Z;
                double Distance(double theta){var at=curve.At(theta,envelope).point;return (at.X-d.X)*(at.X-d.X)+(at.Y-d.Z)*(at.Y-d.Z);}
                double step=Math.PI/64,best=Enumerable.Range(0,128).Select(k=>k*step).OrderBy(Distance).First(),lo=best-step,hi=best+step;
                for(int k=0;k<24;k++){double l=lo+(hi-lo)/3,h=hi-(hi-lo)/3;if(Distance(l)<Distance(h))hi=h;else lo=l;}
                double parameter=(lo+hi)/2;
                bool held=previous!=null&&Vector3d.Between(previous.Portal(centre,i),portals[i]).Length<1e-6;
                if(held&&curve.Contains(new Point2d(d.X,d.Z),round.ApronWidth+round.LaneWidth*round.LaneCount+.3))
                {
                    var edge=curve.At(parameter,envelope).point;portals[i]=new WorldPoint(nextCentre.X+edge.X,nextCentre.Y,nextCentre.Z+edge.Y);d=Vector3d.Between(nextCentre,portals[i]);px=c*d.X+sn*d.Z;pz=-sn*d.X+c*d.Z;
                }
                var tangent=curve.At(parameter,envelope).derivative;double angle=Math.Atan2(-tangent.X,tangent.Z)-yaw;
                return a.With(angle:angle*180/Math.PI,offsetX:px-Math.Cos(angle)*a.Distance,offsetZ:pz-Math.Sin(angle)*a.Distance);
            });
            var fitted=settings.WithRoundabout(round).WithApproaches(approaches);
            if(r.FlushPorts)
            {
                fitted=JunctionTemplates.FlushRoundabout(fitted,nextCentre);
                if(selected>=0)
                {
                    var actual=fitted.Portal(nextCentre,selected);var delta=Vector3d.Between(actual,requested);nextCentre=delta.AddTo(nextCentre);
                }
            }
            return(fitted,nextCentre);
        }
        public static JunctionEditPlan ReconfigureRoundabout(MapDocument map,Junction source,JunctionSettings settings,IReadOnlyList<EntityId> arms)
        {
            settings=settings.WithBoundaryDriven().WithRoundabout(settings.Roundabout.With(automatic:true,flush:true,access:VehicleAccess.All));
            if(settings.Approaches.Count!=source.Arms.Count)settings=JunctionTemplates.RoundBoundary(settings);
            else
            {
                double shift=settings.Roundabout.LaneWidth*settings.Roundabout.LaneCount-source.Settings.Roundabout.LaneWidth*source.Settings.Roundabout.LaneCount;
                if(Math.Abs(shift)>1e-8)settings=settings.WithApproaches(settings.Approaches.Select(a=>a.With(offsetX:a.OffsetX+Math.Cos(a.AngleDegrees*Math.PI/180)*shift,offsetZ:a.OffsetZ+Math.Sin(a.AngleDegrees*Math.PI/180)*shift)));
            }
            return Rebuild(map,source,JunctionTemplates.FlushRoundabout(settings,source.Centre),arms);
        }
        public static JunctionEditPlan MoveApproach(MapDocument map,Junction source,int index,WorldPoint point,bool direction)
        {
            if(source.Roundabout!=null&&!source.Settings.Roundabout.FlushPorts&&!direction)return ReconfigureRoundabout(map,source,source.Settings.WithRoundabout(source.Settings.Roundabout.With(flush:true)),source.Arms);
            var basis=source.Settings.WithBoundaryDriven();var approach=basis.Approaches[index];var start=basis.Portal(source.Centre,index);double yaw=source.Settings.YawDegrees*Math.PI/180;
            double angle=approach.AngleDegrees*Math.PI/180;
            if(direction){var delta=Vector3d.Between(start,point);if(delta.HorizontalLength<1)throw new ArgumentException("Odsuń uchwyt kierunku od kotwicy wlotu.");angle=Math.Atan2(delta.Z,delta.X)-yaw;}else start=point;
            var d=Vector3d.Between(source.Centre,start);double x=Math.Cos(yaw)*d.X+Math.Sin(yaw)*d.Z,z=-Math.Sin(yaw)*d.X+Math.Cos(yaw)*d.Z;
            double radialAngle=Math.Atan2(z,x)*180/Math.PI;double deflection=((angle*180/Math.PI-radialAngle)%360+540)%360-180;
            var settings=basis.WithApproach(index,approach.With(angle:angle*180/Math.PI,offsetX:x-Math.Cos(angle)*approach.Distance,offsetZ:z-Math.Sin(angle)*approach.Distance,deflection:deflection));
            if(source.Roundabout!=null&&!direction)
            {
                if(Vector3d.Between(basis.Portal(source.Centre,index),point).Length<1e-6)return RebuildMovedApproach(map,source,index,settings);
                var fit=FitBoundaryRoundabout(source.Centre,settings,basis,index);
                return RebuildMovedApproach(map,source,index,fit.settings,fit.centre);
            }
            return RebuildMovedApproach(map,source,index,settings);
        }
        public static JunctionEditPlan MoveSplitter(MapDocument map,Junction source,int index,WorldPoint point)
        {
            var basis=source.Settings.WithBoundaryDriven();var approach=basis.Approaches[index];var start=basis.Portal(source.Centre,index);var u=basis.Outward(index);
            var delta=Vector3d.Between(start,point);double len=Math.Max(4.0,Math.Min(40.0,Vector3d.Dot(delta,u)));
            var normal=new Vector3d(u.Z,0,-u.X);double lat=Math.Abs(Vector3d.Dot(delta,normal));
            double width=lat>0.8?Math.Max(1.5,Math.Min(8.0,lat*2)):(approach.SplitterWidth>0.1?approach.SplitterWidth:2.5);
            var next=approach.With(splitterLength:len,splitterWidth:width);var settings=basis.WithApproach(index,next);
            return RebuildMovedApproach(map,source,index,settings);
        }
        public static JunctionEditPlan MoveCornerControl(MapDocument map,Junction source,EntityId from,EntityId to,bool first,WorldPoint point)
        {
            var corners=JunctionGeometry.AutomaticCorners(source,source.Arms.ToDictionary(id=>id,id=>(Road)map.Entities[id]));var c=corners.Single(s=>s.FromArm==from&&s.ToArm==to);var control=first?c.Curve.Control1:c.Curve.Control2;
            var d=Vector3d.Between(control,point);double yaw=source.Settings.YawDegrees*Math.PI/180;var offset=new Point2d(Math.Cos(yaw)*d.X+Math.Sin(yaw)*d.Z,-Math.Sin(yaw)*d.X+Math.Cos(yaw)*d.Z);
            return SetCorner(map,source,from,to,first?offset:(Point2d?)null,first?null:(Point2d?)offset);
        }
        private static ReferenceAlignment DefaultPath(MapDocument map,LaneEndpoint from,LaneEndpoint to)
        {
            var a=new RoadEndpointEditing.EndFrame((Road)map.Entities[from.RoadId],RoadEnd.Start);var b=new RoadEndpointEditing.EndFrame((Road)map.Entities[to.RoadId],RoadEnd.Start);
            var start=a.Port(from.LaneId);var end=b.Port(to.LaneId);var incoming=a.Tangent*-1;var outgoing=b.Tangent;double angle=Math.Acos(Math.Max(-1,Math.Min(1,Vector3d.Dot(incoming,outgoing))));
            double factor=angle<1e-5?1.0/3:(2.0/3)*Math.Tan(angle/4)/Math.Sin(angle/2),length=Vector3d.Between(start,end).HorizontalLength*factor;
            return new ReferenceAlignment(new[]{AlignmentSegment.Bezier(start,(incoming*length).AddTo(start),(outgoing*-length).AddTo(end),end)});
        }
        public static JunctionEditPlan AddMovement(MapDocument map,Junction source,EntityId fromLane,EntityId toLane)
        {
            if(source.Roundabout!=null)throw new ArgumentException("Rondo używa lokalnych wjazdów i wyjazdów, bez bezpośrednich skrótów między wlotami.");
            var from=source.Arms.Select(id=>(Road)map.Entities[id]).FirstOrDefault(r=>r.Lanes.Any(l=>l.Id==fromLane&&l.IsMotorLane&&l.Direction==LaneDirection.AgainstAlignment));
            var to=source.Arms.Select(id=>(Road)map.Entities[id]).FirstOrDefault(r=>r.Lanes.Any(l=>l.Id==toLane&&l.IsMotorLane&&l.Direction==LaneDirection.AlongAlignment));
            if(from==null||to==null||from.Id==to.Id)throw new ArgumentException("Wybierz pas wjeżdżający i wyjeżdżający różnych wlotów.");
            var old=source.Movements.FirstOrDefault(m=>m.From.LaneId==fromLane&&m.To.LaneId==toLane);var incoming=source.Settings.Outward(source.Arms.ToList().IndexOf(from.Id))*-1;var outgoing=source.Settings.Outward(source.Arms.ToList().IndexOf(to.Id));
            var turn=Vector3d.Dot(incoming,outgoing)>Math.Cos(Math.PI/6)?JunctionTurn.Straight:incoming.X*outgoing.Z-incoming.Z*outgoing.X>0?JunctionTurn.Left:JunctionTurn.Right;
            var a=new LaneEndpoint(from.Id,fromLane,RoadEnd.Start);var b=new LaneEndpoint(to.Id,toLane,RoadEnd.Start);
            var movement=old?.WithEnabled(true)??new JunctionMovement(EntityId.New(),a,b,turn,DefaultPath(map,a,b),true,true);
            var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements.Where(m=>old==null||m.Id!=old.Id).Append(movement),source.Corners,source.Islands,source.Roundabout,source.Controls);
            return Rebuild(map,source,source.Settings,authoring:author);
        }
        public static JunctionEditPlan SetPath(MapDocument map,Junction source,EntityId id,ReferenceAlignment path,bool automatic=false)
        {
            var movement=source.Movements.Single(m=>m.Id==id);var changed=movement.WithPath(automatic?DefaultPath(map,movement.From,movement.To):path,!automatic);
            var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements.Select(m=>m.Id==id?changed:m),source.Corners,source.Islands,source.Roundabout,source.Controls);
            return Rebuild(map,source,source.Settings,authoring:author);
        }
        public static JunctionEditPlan InsertPathKnot(MapDocument map,Junction source,EntityId id)
        {var path=source.Movements.Single(m=>m.Id==id).Path;if(path.Segments.Count>=8)throw new ArgumentException("Tor obsługuje do ośmiu segmentów.");int index=path.Segments.Select((s,i)=>(length:Vector3d.Between(s.Start,s.Control1).Length+Vector3d.Between(s.Control1,s.Control2).Length+Vector3d.Between(s.Control2,s.End).Length,index:i)).OrderByDescending(p=>p.length).First().index;return SetPath(map,source,id,AlignmentEditing.Insert(path,index+0.5));}
        public static JunctionEditPlan MovePathControl(MapDocument map,Junction source,EntityId id,int segment,ControlKind kind,WorldPoint point)
        {
            var path=source.Movements.Single(m=>m.Id==id).Path;var first=path.Segments[0];var last=path.Segments.Last();
            if(segment==0&&kind==ControlKind.Start||segment==path.Segments.Count-1&&kind==ControlKind.End)throw new ArgumentException("Końce toru pozostają na zaczepach pasów.");
            if(segment==0&&kind==ControlKind.Control1){var d=CurveMath.Derivative(first,0).Normalized;point=(d*Math.Max(0.2,Vector3d.Dot(Vector3d.Between(first.Start,point),d))).AddTo(first.Start);}
            if(segment==path.Segments.Count-1&&kind==ControlKind.Control2){var d=CurveMath.Derivative(last,1).Normalized;point=(d*-Math.Max(0.2,Vector3d.Dot(Vector3d.Between(point,last.End),d))).AddTo(last.End);}
            return SetPath(map,source,id,AlignmentEditing.Move(path,segment,kind,new WorldPoint(point.X,source.Centre.Y,point.Z),TangentMode.Aligned));
        }
        public static JunctionEditPlan SetIsland(MapDocument map,Junction source,JunctionIsland island,EntityId? remove=null)
        {
            var list=source.Islands.Where(i=>i.Id!=(island?.Id??remove)).ToList();if(island!=null)list.Add(island);
            var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements,source.Corners,list,source.Roundabout,source.Controls);
            return Rebuild(map,source,source.Settings,authoring:author,resolveIslandConflicts:true);
        }
        public static JunctionEditPlan MoveIslandVertex(MapDocument map,Junction source,EntityId island,int vertex,WorldPoint point)
        {
            var value=source.Islands.Single(i=>i.Id==island);var points=value.Contour.ToArray();if(vertex<0||vertex>=points.Length)throw new ArgumentOutOfRangeException(nameof(vertex));
            var d=Vector3d.Between(source.Centre,point);double a=source.Settings.YawDegrees*Math.PI/180;points[vertex]=new Point2d(Math.Cos(a)*d.X+Math.Sin(a)*d.Z,-Math.Sin(a)*d.X+Math.Cos(a)*d.Z);
            return SetIsland(map,source,value.With(contour:points));
        }
        public static JunctionEditPlan MoveIsland(MapDocument map,Junction source,EntityId id,WorldPoint point)
        {
            var island=source.Islands.Single(i=>i.Id==id);var d=Vector3d.Between(source.Centre,point);double a=source.Settings.YawDegrees*Math.PI/180;
            double dx=Math.Cos(a)*d.X+Math.Sin(a)*d.Z-island.Contour.Average(p=>p.X),dz=-Math.Sin(a)*d.X+Math.Cos(a)*d.Z-island.Contour.Average(p=>p.Y);
            return SetIsland(map,source,island.With(contour:island.Contour.Select(p=>new Point2d(p.X+dx,p.Y+dz))));
        }
        public static JunctionEditPlan RouteAroundIslands(MapDocument map,Junction source,EntityId movementId)
        {
            if(source.Roundabout!=null)throw new ArgumentException("Łącznik ronda poprawiaj jego ręcznymi punktami lub pozycją wlotu.");
            var movement=source.Movements.Single(m=>m.Id==movementId);var roads=source.Arms.ToDictionary(id=>id,id=>(Road)map.Entities[id]);var shape=JunctionGeometry.Build(source,roads,false);
            var from=new RoadEndpointEditing.EndFrame(roads[movement.From.RoadId],RoadEnd.Start);var to=new RoadEndpointEditing.EndFrame(roads[movement.To.RoadId],RoadEnd.Start);
            var start=from.Port(movement.From.LaneId);var end=to.Port(movement.To.LaneId);var incoming=from.Tangent*-1;var outgoing=to.Tangent;var direction=Vector3d.Between(start,end).Normalized;var right=new Vector3d(direction.Z,0,-direction.X);var middle=CurveMath.Lerp(start,end,0.5);
            foreach(double offset in new[]{3.0,5,8,12,18,25,35,50})foreach(int sign in new[]{-1,1})foreach(double scale in new[]{1.0,0.75,1.25})
            {
                var p=(right*(offset*sign)).AddTo(middle);double a=Vector3d.Between(start,p).Length/3*scale,b=Vector3d.Between(p,end).Length/3*scale;
                var path=new ReferenceAlignment(new[]{AlignmentSegment.Bezier(start,(incoming*a).AddTo(start),(direction*-a).AddTo(p),p),AlignmentSegment.Bezier(p,(direction*b).AddTo(p),(outgoing*-b).AddTo(end),end)});
                var candidate=movement.WithPath(path,true).WithEnabled(true);if(!shape.PathFits(source,candidate))continue;
                var author=new Junction(source.Id,source.Centre,source.Settings,source.Arms,source.Movements.Select(m=>m.Id==movementId?candidate:m),source.Corners,source.Islands,source.Roundabout,source.Controls);
                return Rebuild(map,source,source.Settings,authoring:author);
            }
            throw new ArgumentException("Brak bezpiecznego prostego objazdu. Przesuń wyspę, powiększ plac lub popraw tor ręcznymi punktami.");
        }
        public static JunctionEditPlan Rebuild(MapDocument map,Junction source,JunctionSettings settings,IReadOnlyList<EntityId> armIds=null,Junction authoring=null,WorldPoint? centre=null,bool resolveIslandConflicts=false)
        {
            if(!map.Entities.TryGetValue(source.Id,out var current)||!ReferenceEquals(current,source))throw new InvalidOperationException("Nieaktualne skrzyżowanie.");
            var proposal=JunctionGenerator.Create(map,centre??source.Centre,settings,authoring??source,armIds:armIds,deferPlacement:true,resolveIslandConflicts:resolveIslandConflicts);
            if(!proposal.Valid)throw new ArgumentException(proposal.Error);
            var removed=source.OwnedRoads.Except(proposal.Junction.OwnedRoads).ToHashSet();var upserts=proposal.Roads.ToDictionary(r=>r.Id,r=>(MapEntity)r);var junctions=new Dictionary<EntityId,Junction>{{source.Id,proposal.Junction}};var deletes=new HashSet<EntityId>(removed);
            var geometries=new Dictionary<EntityId,JunctionGeometry>{{source.Id,proposal.Geometry}};
            Road Road(EntityId id)=>upserts.TryGetValue(id,out var e)?(Road)e:(Road)map.Entities[id];
            bool Valid(LaneEndpoint e,bool exit)
            {
                if(removed.Contains(e.RoadId))return false;var road=Road(e.RoadId);var lane=road.Lanes.FirstOrDefault(l=>l.Id==e.LaneId);
                return lane!=null&&lane.IsTrafficLane&&((lane.Direction==LaneDirection.AlongAlignment)==(e.End==RoadEnd.End))==exit;
            }
            var links=new List<LaneConnection>();
            var rootRing=source.Roundabout?.Sections.Select(s=>s.RoadId).ToHashSet()??new HashSet<EntityId>();
            foreach(var link in map.Entities.Values.OfType<LaneConnection>().OrderBy(c=>c.Id))
            {if(rootRing.Contains(link.From.RoadId)&&rootRing.Contains(link.To.RoadId))continue;if(Valid(link.From,true)&&Valid(link.To,false))links.Add(link);else deletes.Add(link.Id);}
            if(proposal.Junction.Roundabout!=null)links.AddRange(RoundaboutGenerator.Continuations(proposal.Junction,proposal.Roads.ToDictionary(r=>r.Id),map.Entities.Values.OfType<LaneConnection>()));
            var adjacency=new Dictionary<(EntityId,RoadEnd),List<(LaneEndpoint own,LaneEndpoint other)>>();
            void Add(LaneEndpoint a,LaneEndpoint b){var key=(a.RoadId,a.End);if(!adjacency.TryGetValue(key,out var list))adjacency.Add(key,list=new List<(LaneEndpoint,LaneEndpoint)>());list.Add((a,b));}
            foreach(var link in links){Add(link.From,link.To);Add(link.To,link.From);}
            var queue=new Queue<(EntityId road,RoadEnd end)>();var assigned=new HashSet<(EntityId,RoadEnd)>();
            void Enqueue(EntityId id,RoadEnd end){if(assigned.Add((id,end)))queue.Enqueue((id,end));}
            foreach(var id in proposal.Junction.Arms)Enqueue(id,RoadEnd.End);
            bool Changed(Road a,Road b,RoadEnd end)
            {
                var x=new RoadEndpointEditing.EndFrame(a,end);var y=new RoadEndpointEditing.EndFrame(b,end);
                if(Vector3d.Between(x.Point,y.Point).Length>1e-7||Vector3d.Dot(x.Tangent,y.Tangent)<1-1e-10)return true;
                return a.Lanes.Where(l=>l.IsTrafficLane&&b.Lanes.Any(n=>n.Id==l.Id)).Any(l=>Math.Abs(x.Section.Widths[x.Index(l.Id)]-y.Section.Widths[y.Index(l.Id)])>1e-7);
            }
            while(queue.Count>0)
            {
                var key=queue.Dequeue();if(!adjacency.TryGetValue((key.road,key.end),out var edges))continue;
                foreach(var group in edges.GroupBy(e=>(e.other.RoadId,e.other.End)))
                {
                    var endpoint=group.Key;if(assigned.Contains(endpoint))continue;var pairs=group.ToArray();var pivot=pairs[0];var before=Road(endpoint.RoadId);var parent=Road(key.road);
                    var owner=map.Entities.Values.OfType<Junction>().FirstOrDefault(j=>j.Arms.Contains(before.Id));
                    if(owner==null)
                    {
                        var candidate=RoadEndpointEditing.Attach(before,endpoint.End,pivot.other.LaneId,parent,key.end,pivot.own.LaneId);
                        for(int attempt=0;attempt<6;attempt++)
                        {
                            candidate=FitWidths(before,candidate,endpoint.End,parent,key.end,pairs.Select(p=>(p.other.LaneId,p.own.LaneId)).ToArray());
                            candidate=RoadEndpointEditing.Attach(candidate,endpoint.End,pivot.other.LaneId,parent,key.end,pivot.own.LaneId);
                            var a=new RoadEndpointEditing.EndFrame(candidate,endpoint.End);var b=new RoadEndpointEditing.EndFrame(parent,key.end);
                            if(pairs.All(p=>Vector3d.Between(a.Port(p.other.LaneId),b.Port(p.own.LaneId)).Length<0.00001&&Math.Abs(a.Section.Widths[a.Index(p.other.LaneId)]-b.Section.Widths[b.Index(p.own.LaneId)])<0.00001))break;
                        }
                        upserts[before.Id]=candidate;Enqueue(before.Id,endpoint.End);var far=endpoint.End==RoadEnd.Start?RoadEnd.End:RoadEnd.Start;if(Changed(before,candidate,far))Enqueue(before.Id,far);
                    }
                    else
                    {
                        if(endpoint.End!=RoadEnd.End)throw new ArgumentException("Zewnętrzne połączenie nie może prowadzić do wnętrza węzła.");
                        var original=junctions.TryGetValue(owner.Id,out var updated)?updated:owner;
                        var parentFrame=new RoadEndpointEditing.EndFrame(parent,key.end);var oldFrame=new RoadEndpointEditing.EndFrame(before,endpoint.End);
                        var widths=pairs.Select(p=>parentFrame.Section.Widths[parentFrame.Index(p.own.LaneId)]).ToArray();if(widths.Max()-widths.Min()>0.001)throw new ArgumentException("Połączony wlot wymaga niejednakowych szerokości pasów. Rozdziel przekroje profilem przejścia.");
                        var tangent=parentFrame.Tangent*(key.end==endpoint.End?-1:1);int index=original.Arms.ToList().IndexOf(before.Id);var approach=original.Settings.Approaches[index].With(width:widths[0]);
                        var p=approach.Profile();var temp=p.Apply(before);var section=RoadCrossSection.At(temp,0,100);
                        int lane=oldFrame.Index(pivot.other.LaneId);var right=new Vector3d(tangent.Z,0,-tangent.X);var end=(right*-section.Centre(lane)).AddTo(parentFrame.Port(pivot.own.LaneId));
                        var start=(tangent*-approach.Length).AddTo(end);double yaw=original.Settings.YawDegrees*Math.PI/180;var offset=Vector3d.Between(original.Centre,original.Settings.BoundaryDriven?end:start);
                        double angle=Math.Atan2(tangent.Z,tangent.X)-yaw;double x=Math.Cos(yaw)*offset.X+Math.Sin(yaw)*offset.Z,z=-Math.Sin(yaw)*offset.X+Math.Cos(yaw)*offset.Z;
                        approach=approach.With(angle:angle*180/Math.PI,offsetX:x-Math.Cos(angle)*approach.Distance,offsetZ:z-Math.Sin(angle)*approach.Distance);
                        if(Math.Abs(end.Y-original.Centre.Y)>0.001)throw new ArgumentException("Połączone skrzyżowania są na wspólnym poziomie; zmiana wysokości wymaga najazdu.");
                        var rebuilt=JunctionGenerator.Create(map,original.Centre,original.Settings.WithApproach(index,approach),original,deferPlacement:true);
                        if(!rebuilt.Valid)throw new ArgumentException("Połączony węzeł: "+rebuilt.Error);junctions[original.Id]=rebuilt.Junction;geometries[original.Id]=rebuilt.Geometry;
                        if(rebuilt.Junction.Roundabout!=null)
                        {var ring=original.Roundabout.Sections.Select(s=>s.RoadId).ToHashSet();links.RemoveAll(c=>ring.Contains(c.From.RoadId)&&ring.Contains(c.To.RoadId));links.AddRange(RoundaboutGenerator.Continuations(rebuilt.Junction,rebuilt.Roads.ToDictionary(r=>r.Id),map.Entities.Values.OfType<LaneConnection>()));}
                        foreach(var road in rebuilt.Roads){var old=Road(road.Id);upserts[road.Id]=road;if(road.Id==before.Id||Changed(old,road,RoadEnd.End))Enqueue(road.Id,RoadEnd.End);}
                    }
                }
            }
            foreach(var link in links.Where(c=>upserts.ContainsKey(c.From.RoadId)||upserts.ContainsKey(c.To.RoadId)))
            {
                var a=new RoadEndpointEditing.EndFrame(Road(link.From.RoadId),link.From.End);var b=new RoadEndpointEditing.EndFrame(Road(link.To.RoadId),link.To.End);
                if(Vector3d.Between(a.Port(link.From.LaneId),b.Port(link.To.LaneId)).Length>0.001||Vector3d.Dot(a.Tangent,b.Tangent)*(link.From.End==link.To.End?-1:1)<0.999999)
                    throw new ArgumentException("Ograniczenia połączonych wlotów są sprzeczne. Rozsuń węzły lub popraw przekrój; mapa pozostaje bez zmian.");
            }
            var crossingRemaps=new List<RoadStationRemap>();foreach(var road in upserts.Values.OfType<Road>().Where(r=>map.Entities.TryGetValue(r.Id,out var e)&&e is Road))
            {var old=(Road)map.Entities[road.Id];var a=AlignmentTable.Build(old.Alignment,old.Elevation);var b=AlignmentTable.Build(road.Alignment,road.Elevation);crossingRemaps.Add(new RoadStationRemap(old.Id,road.Id,0,a.Length,old.Lanes.Where(l=>road.Lanes.Any(n=>n.Id==l.Id)).ToDictionary(l=>l.Id,l=>l.Id),s=>b.StationAtParameter(a.ParameterAtStation(s))));}
            foreach(var rule in map.Entities.Values.OfType<SpeedLimit>())
            {
                if(removed.Contains(rule.RoadId)){deletes.Add(rule.Id);continue;}
                if(!upserts.TryGetValue(rule.RoadId,out var e)||!(e is Road next))continue;var old=(Road)map.Entities[rule.RoadId];
                if(rule.LaneId.HasValue&&!next.Lanes.Any(l=>l.Id==rule.LaneId)){deletes.Add(rule.Id);continue;}
                var a=AlignmentTable.Build(old.Alignment,old.Elevation);var b=AlignmentTable.Build(next.Alignment,next.Elevation);
                if(rule.StationMetres>a.Length+1e-7)throw new ArgumentException("Reguła leży poza drogą. Popraw ją przed przebudową.");
                bool ring=junctions.Values.Any(j=>j.Roundabout?.Sections.Any(s=>s.RoadId==next.Id)==true);
                upserts[rule.Id]=rule.WithAnchor(next.Id,rule.LaneId,ring?rule.StationMetres/a.Length*b.Length:b.StationAtParameter(a.ParameterAtStation(rule.StationMetres)));
            }
            foreach(var link in links)if(!map.Entities.TryGetValue(link.Id,out var old)||!ReferenceEquals(old,link)){deletes.Remove(link.Id);upserts[link.Id]=link;}
            foreach(var link in map.Entities.Values.OfType<LaneConnection>())if(!links.Any(c=>c.Id==link.Id))deletes.Add(link.Id);
            foreach(var j in junctions.Values)upserts[j.Id]=j;
            int blocked=source.Movements.Count(m=>m.Enabled&&proposal.Junction.Movements.Any(n=>n.Id==m.Id&&!n.Enabled));
            var plan=new JunctionEditPlan(map,proposal.Junction,upserts.Values,deletes,$"Przebudowano węzły: {junctions.Count}, odcinki: {upserts.Values.OfType<Road>().Count()}. "+(blocked>0?$"Wyspa zablokowała {blocked} przejazdów; popraw ich tory i włącz je ręcznie. ":"")+$"Usunięte wloty: {removed.Count}, zależne obiekty: {deletes.Count-removed.Count}. Ctrl+Z cofa całość.",geometries,crossingRemaps);
            var final=plan.Apply(map,map.Revision);PedestrianCrossings.Analyze(final,scope:upserts.Values.OfType<Road>().Select(r=>r.Id).ToHashSet());
            foreach(var road in upserts.Values.OfType<Road>()){var g=RoadGeometry.Build(road);if(!map.Area.Contains(g.Bounds.Min)||!map.Area.Contains(g.Bounds.Max))throw new ArgumentException("Przebudowana nawierzchnia wychodzi poza mapę.");}
            foreach(var j in junctions.Values)
            {
                var own=j.OwnedRoads.ToHashSet();var without=final.WithEntities(final.Entities.Values.Where(e=>e.Id!=j.Id&&!own.Contains(e.Id)&&!(e is LaneConnection c&&(own.Contains(c.From.RoadId)||own.Contains(c.To.RoadId)))&&!(e is SpeedLimit r&&own.Contains(r.RoadId))&&!(e is SignalHead h&&h.Kind==SignalKind.Vehicle&&own.Contains(h.Target))&&!(e is TrafficBoundary b&&own.Contains(b.RoadId))),final.Revision);
                var roads=j.OwnedRoads.Select(id=>(Road)final.Entities[id]).ToArray();JunctionRules.ValidatePlacement(without,j,roads,geometries[j.Id],null);
            }
            return plan;
        }
        private static Road FitWidths(Road original,Road candidate,RoadEnd end,Road target,RoadEnd targetEnd,(EntityId own,EntityId other)[] pairs)
        {
            var before=AlignmentTable.Build(original.Alignment,original.Elevation);var axis=AlignmentTable.Build(candidate.Alignment,candidate.Elevation);var tf=new RoadEndpointEditing.EndFrame(target,targetEnd);double length=axis.Length,blend=Math.Min(30,length/3);
            var values=pairs.ToDictionary(p=>p.own,p=>tf.Section.Widths[tf.Index(p.other)]);
            if(pairs.Length==candidate.Lanes.Count(l=>l.IsMotorLane)&&pairs.Length==target.Lanes.Count(l=>l.IsMotorLane))
            {
                var a=candidate.Lanes;var b=target.Lanes;bool reverse=end==targetEnd;
                foreach(bool left in new[]{true,false})
                {int i=left?0:a.Count-1,j=left!=reverse?0:b.Count-1;if(a[i].Kind==LaneKind.Shoulder&&b[j].Kind==LaneKind.Shoulder)values[a[i].Id]=tf.Section.Widths[j];}
            }
            var lanes=original.Lanes.Select(l=>
            {
                if(!values.TryGetValue(l.Id,out double width))return l;
                double boundary=end==RoadEnd.Start?blend:length-blend;
                double At(double s)=>l.WidthAt(s/length*before.Length,before.Length);
                var stations=new[]{0.0,length,boundary}.Concat(l.WidthProfile?.Stations(before.Length).Select(s=>s/before.Length*length).Where(s=>s>0&&s<length&&(end==RoadEnd.Start?s>boundary:s<boundary))??Array.Empty<double>()).Distinct().OrderBy(s=>s);
                return new Lane(l.Id,l.Direction,l.WidthMetres,l.Kind,l.Access,l.RightMarking,l.Turns,new LaneWidthProfile(stations.Select(s=>new LaneWidthKey(s,end==RoadEnd.Start?s<boundary?width+(At(boundary)-width)*s/blend:At(s):s>boundary?At(boundary)+(width-At(boundary))*(s-boundary)/blend:At(s))),WidthCoordinate.ReferenceMetres),l.Carriageway);
            }).ToArray();
            var road=candidate.With(lanes:lanes);return RoadProfiles.RepairRelations(RoadProfileDefinition.FromRoad(road),length).Apply(road);
        }
    }
}
