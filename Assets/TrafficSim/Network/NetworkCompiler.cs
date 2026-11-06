using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using TrafficSim.Core;
using TrafficSim.Geometry;

namespace TrafficSim.Network
{
    public static class NetworkCompiler
    {
        public static NetworkCompilation Compile(MapDocument map,NetworkCompileOptions options=null)
        {
            options=options??new NetworkCompileOptions();var issues=new List<NetworkIssue>();
            var roads=map.Entities.Values.OfType<Road>().OrderBy(r=>r.Id).ToArray();var axes=new Dictionary<EntityId,AlignmentTable>();var physicalGeometry=new Dictionary<EntityId,RoadGeometry>();
            void Issue(NetworkSeverity severity,string code,EntityId id,string text,EntityId? lane=null)=>issues.Add(new NetworkIssue(severity,code,id,text,lane));
            foreach(var road in roads)
            {
                try{var geometry=RoadGeometry.Build(road);axes.Add(road.Id,geometry.Axis);physicalGeometry.Add(road.Id,geometry);if(!map.Area.Contains(geometry.Bounds.Min)||!map.Area.Contains(geometry.Bounds.Max))Issue(NetworkSeverity.Error,"OutsideMap",road.Id,"Nawierzchnia wychodzi poza mapę.");}
                catch(ArgumentException e){Issue(NetworkSeverity.Error,"RoadGeometry",road.Id,e.Message);}
            }
            if(issues.Any(i=>i.Severity==NetworkSeverity.Error))return new NetworkCompilation(null,issues,0,false);

            var crossingData=map.Entities.Values.OfType<PedestrianCrossing>().GroupBy(c=>c.RoadId).ToDictionary(g=>g.Key,g=>g.ToArray());
            var lanes=new List<CompiledLane>();var nodes=new List<NetworkNode>();var edges=new List<NetworkEdge>();
            var laneIndex=new Dictionary<EntityId,int>();var laneNodes=new Dictionary<EntityId,SortedDictionary<double,int>>();
            WorldPoint Point(Road road,int index,double s)
            {var axis=axes[road.Id];double p=axis.ParameterAtStation(s);var t=axis.AxisDerivative(p);var right=new Vector3d(t.Z,0,-t.X).Normalized;return (right*RoadCrossSection.At(road,s,axis.Length).Centre(index)).AddTo(axis.PointAt(p));}
            foreach(var road in roads)
            {
                var axis=axes[road.Id];int count=(int)Math.Ceiling(axis.Length/options.GraphStepMetres);
                if(count>200000) {Issue(NetworkSeverity.Error,"GraphBudget",road.Id,"Odcinek przekracza budżet kompilacji. Podziel go lub zwiększ krok grafu.");continue;}
                // Endpoints are authoring values, not results of a round trip through multiplication/division.
                var stations=new SortedSet<double>{0,axis.Length};
                for(int i=1;i<count;i++)stations.Add(axis.Length*(i/(double)count));
                foreach(double s in RoadCrossSection.Breakpoints(road,axis.Length))stations.Add(s);
                foreach(var r in road.LaneRelations){stations.Add(r.Start*axis.Length);stations.Add(r.End*axis.Length);}
                if(crossingData.TryGetValue(road.Id,out var crossings))foreach(var c in crossings)foreach(double s in new[]{c.Station-c.Width/2,c.Station+c.Width/2,c.Station-c.Width/2-1,c.Station+c.Width/2+1})if(s>0&&s<axis.Length)stations.Add(s);
                var ss=stations.ToArray();
                for(int index=0;index<road.Lanes.Count;index++)
                {
                    var lane=road.Lanes[index];if(!lane.IsTrafficLane||ss.All(s=>lane.WidthAt(s,axis.Length)<1e-6))continue;
                    int li=lanes.Count;laneIndex.Add(lane.Id,li);var table=new SortedDictionary<double,int>();laneNodes.Add(lane.Id,table);
                    foreach(double s in ss){table.Add(s,nodes.Count);nodes.Add(new NetworkNode(li,s,lane.WidthAt(s,axis.Length),Point(road,index,s)));}
                    var geometryStations=new SortedSet<double>(axis.Samples.Select(s=>s.Station).Concat(ss));var geometry=geometryStations.Select(s=>Point(road,index,s)).ToArray();var gs=geometryStations.ToArray();
                    double length=0;for(int i=1;i<geometry.Length;i++)if(lane.WidthAt((gs[i-1]+gs[i])/2,axis.Length)>1e-6)length+=Vector3d.Between(geometry[i-1],geometry[i]).Length;
                    var travel=lane.Direction==LaneDirection.AlongAlignment?table.Values.ToArray():table.Values.Reverse().ToArray();
                    int entry=travel.Where(n=>nodes[n].Width>0.05).DefaultIfEmpty(-1).First(),exit=travel.Where(n=>nodes[n].Width>0.05).DefaultIfEmpty(-1).Last();
                    lanes.Add(new CompiledLane(road,lane,entry,exit,lane.Direction==LaneDirection.AlongAlignment?geometry:geometry.Reverse(),lane.Direction==LaneDirection.AlongAlignment?geometryStations:geometryStations.Reverse(),length));
                    for(int k=1;k<ss.Length;k++)
                    {
                        if(lane.WidthAt((ss[k]+ss[k-1])/2,axis.Length)<1e-6)continue;
                        int a=table[ss[k-1]],b=table[ss[k]];if(lane.Direction==LaneDirection.AgainstAlignment)(a,b)=(b,a);
                        var positions=geometryStations.Where(s=>s>=ss[k-1]&&s<=ss[k]).Select(s=>Point(road,index,s)).ToArray();double d=0;for(int j=1;j<positions.Length;j++)d+=Vector3d.Between(positions[j-1],positions[j]).Length;
                        edges.Add(new NetworkEdge(a,b,NetworkEdgeKind.Traverse,lane.Id,lane.Access,d));
                    }
                }
                foreach(var relation in road.LaneRelations)
                {
                    var from=road.Lanes.First(l=>l.Id==relation.From);var to=road.Lanes.First(l=>l.Id==relation.To);
                    if(!laneNodes.ContainsKey(from.Id)||!laneNodes.ContainsKey(to.Id)){Issue(NetworkSeverity.Error,"InactiveRelation",relation.Id,"Relacja odwołuje się do całkowicie nieczynnego pasa.");continue;}
                    double a=relation.Start*axis.Length,b=relation.End*axis.Length;var kind=relation.Kind==LaneRelationKind.LaneChange?NetworkEdgeKind.LaneChange:relation.Kind==LaneRelationKind.Merge?NetworkEdgeKind.Merge:NetworkEdgeKind.Split;
                    if(from.Direction==LaneDirection.AgainstAlignment&&kind!=NetworkEdgeKind.LaneChange){(from,to)=(to,from);kind=kind==NetworkEdgeKind.Merge?NetworkEdgeKind.Split:NetworkEdgeKind.Merge;}
                    var cuts=kind==NetworkEdgeKind.LaneChange?ss.Where(s=>s>=a&&s<=b).ToArray():new[]{a,b};
                    for(int k=1;k<cuts.Length;k++)
                    {
                        double s0=from.Direction==LaneDirection.AlongAlignment?cuts[k-1]:cuts[k],s1=from.Direction==LaneDirection.AlongAlignment?cuts[k]:cuts[k-1];
                        int x=laneNodes[from.Id][s0],y=laneNodes[to.Id][s1];
                        int fi=road.Lanes.ToList().IndexOf(from),ti=road.Lanes.ToList().IndexOf(to);double lo=Math.Min(s0,s1),hi=Math.Max(s0,s1);
                        var path=new[]{lo,hi}.Concat(axis.Samples.Select(s=>s.Station).Where(s=>s>lo&&s<hi)).Distinct().OrderBy(s=>s)
                            .Select(s=>CurveMath.Lerp(Point(road,fi,s),Point(road,ti,s),(s-s0)/(s1-s0))).ToArray();
                        double distance=0;for(int j=1;j<path.Length;j++)distance+=Vector3d.Between(path[j-1],path[j]).Length;
                        edges.Add(new NetworkEdge(x,y,kind,relation.Id,from.Access&to.Access,distance));
                    }
                }
                if(nodes.Count>2000000||edges.Count>4000000){Issue(NetworkSeverity.Error,"GraphBudget",road.Id,"Przekroczono budżet grafu szkicu.");break;}
            }
            if(issues.Any(i=>i.Severity==NetworkSeverity.Error))return new NetworkCompilation(null,issues,0,false);
            var used=new HashSet<(EntityId,EntityId,RoadEnd)>();var pairs=new HashSet<(EntityId,EntityId,RoadEnd,EntityId,EntityId,RoadEnd)>();
            int Endpoint(LaneEndpoint e)=>laneNodes[e.LaneId][e.End==RoadEnd.Start?0:axes[e.RoadId].Length];
            foreach(var connection in map.Entities.Values.OfType<LaneConnection>().OrderBy(c=>c.Id))
            {
                var a=(Road)map.Entities[connection.From.RoadId];var b=(Road)map.Entities[connection.To.RoadId];int x=Endpoint(connection.From),y=Endpoint(connection.To);
                var fa=new RoadEndpointEditing.EndFrame(a,connection.From.End);var fb=new RoadEndpointEditing.EndFrame(b,connection.To.End);
                if(!used.Add((a.Id,connection.From.LaneId,connection.From.End))||!used.Add((b.Id,connection.To.LaneId,connection.To.End)))
                    Issue(NetworkSeverity.Error,"OccupiedSocket",connection.Id,"Wielokrotne bezpośrednie połączenie tego samego zaczepu.");
                double dot=Vector3d.Dot(fa.Tangent,fb.Tangent)*(connection.From.End==connection.To.End?-1:1);
                if(Vector3d.Between(nodes[x].Point,nodes[y].Point).Length>0.2||dot<0.98)
                {Issue(NetworkSeverity.Error,"ConnectionGeometry",connection.Id,"Połączenie ma odstęp, inną wysokość lub niezgodne styczne.");continue;}
                if(Math.Abs(nodes[x].Width-nodes[y].Width)>0.05)Issue(NetworkSeverity.Warning,"WidthMismatch",connection.Id,"Różne szerokości połączonych pasów; rozważ profil przejścia.");
                edges.Add(new NetworkEdge(x,y,NetworkEdgeKind.Continuation,connection.Id,lanes[nodes[x].Lane].Access&lanes[nodes[y].Lane].Access,Vector3d.Between(nodes[x].Point,nodes[y].Point).Length));
                pairs.Add((connection.From.RoadId,connection.From.LaneId,connection.From.End,connection.To.RoadId,connection.To.LaneId,connection.To.End));
            }
            var movements=new List<CompiledJunctionMovement>();var conflicts=new List<JunctionConflict>();var compiledIslands=new List<CompiledJunctionIsland>();var physicalJunctions=new Dictionary<EntityId,JunctionGeometry>();
            foreach(var junction in map.Entities.Values.OfType<Junction>().OrderBy(j=>j.Id))
            {
                try
                {
                    var geometry=JunctionGeometry.Build(junction,roads.ToDictionary(r=>r.Id));physicalJunctions.Add(junction.Id,geometry);
                    compiledIslands.AddRange(geometry.Islands.Select(i=>new CompiledJunctionIsland(junction,i)));
                    foreach(var move in junction.Movements.Where(m=>m.Enabled).OrderBy(m=>m.Id))
                    {
                        int x=Endpoint(move.From),y=Endpoint(move.To);var compiled=new CompiledJunctionMovement(junction.Id,move,geometry.Paths[move.Id],junction.Roundabout==null?JunctionMovementRole.Crossing:junction.Roundabout.Bypasses.Any(b=>b.Id==move.Id)?JunctionMovementRole.RoundaboutBypass:junction.Arms.Contains(move.From.RoadId)?JunctionMovementRole.RoundaboutEntry:JunctionMovementRole.RoundaboutExit);movements.Add(compiled);
                        used.Add((move.From.RoadId,move.From.LaneId,move.From.End));used.Add((move.To.RoadId,move.To.LaneId,move.To.End));
                        edges.Add(new NetworkEdge(x,y,NetworkEdgeKind.Junction,move.Id,geometry.MovementAccess[move.Id],compiled.LengthMetres));
                    }
                    conflicts.AddRange(JunctionConflicts.Build(junction,geometry));
                }
                catch(ArgumentException e){Issue(NetworkSeverity.Error,"JunctionGeometry",junction.Id,e.Message);}
            }
            foreach(var conflict in RoadClearance.Analyze(map,prepared:physicalGeometry,preparedJunctions:physicalJunctions))Issue(options.SimulationReadiness?NetworkSeverity.Error:NetworkSeverity.Warning,conflict.Code,conflict.First,conflict.Message);
            var boundaryGeometry=TrafficBoundaries.Analyze(map,issues,options.SimulationReadiness);var compiledBoundaries=Array.AsReadOnly(boundaryGeometry.Where(g=>g.Valid).Select(g=>new CompiledTrafficBoundary(g,laneIndex)).ToArray());foreach(var g in boundaryGeometry.Where(g=>g.Valid))foreach(var p in g.Sources.Concat(g.Destinations))used.Add((p.RoadId,p.LaneId,p.End));
            var ports=new RoadPorts(roads,r=>axes[r.Id],preferred:map.Entities.Values.OfType<LaneConnection>(),junctions:map.Entities.Values.OfType<Junction>());int open=0;
            foreach(var port in ports.Ports)
            {
                var p=port.Endpoint;
                if(!used.Contains((p.RoadId,p.LaneId,p.End))){open++;Issue(options.SimulationReadiness?NetworkSeverity.Error:NetworkSeverity.Warning,"OpenPort",p.RoadId,port.IsJunctionPort?"Brak dozwolonego przejazdu przez skrzyżowanie.":"Brak "+(port.Exit?"kontynuacji":"dopływu")+" pasa na "+(p.End==RoadEnd.Start?"początku":"końcu")+" drogi.",p.LaneId);}
                if(port.Exit&&port.Peer!=null&&!pairs.Contains((p.RoadId,p.LaneId,p.End,port.Peer.Endpoint.RoadId,port.Peer.Endpoint.LaneId,port.Peer.Endpoint.End)))
                    Issue(NetworkSeverity.Warning,"MissingConnection",p.RoadId,"Pas styka się z innym, ale brakuje zapisanego połączenia.",p.LaneId);
            }
            var speeds=new List<CompiledSpeedLimit>();
            foreach(var rule in map.Entities.Values.OfType<SpeedLimit>().OrderBy(r=>r.Id))
            {
                if(rule.StationMetres>axes[rule.RoadId].Length+0.001){Issue(NetworkSeverity.Error,"RuleOutsideRoad",rule.Id,"Reguła leży poza długością drogi.");continue;}
                if(rule.LaneId.HasValue&&(!laneIndex.ContainsKey(rule.LaneId.Value)||((Road)map.Entities[rule.RoadId]).Lanes.First(l=>l.Id==rule.LaneId.Value).WidthAt(rule.StationMetres,axes[rule.RoadId].Length)<0.05))
                {Issue(NetworkSeverity.Error,"InactiveRule",rule.Id,"Reguła wskazuje nieczynny fragment pasa.");continue;}
                var affected=lanes.Select((l,i)=>(l,i)).Where(p=>p.l.RoadId==rule.RoadId&&(!rule.LaneId.HasValue||p.l.LaneId==rule.LaneId)&&(!rule.Direction.HasValue||p.l.Direction==rule.Direction.Value)).ToArray();
                if(affected.Length==0)Issue(NetworkSeverity.Error,"InactiveRule",rule.Id,"Brak czynnego pasa zgodnego z kierunkiem znaku.");
                if(rule.Kind==SpeedRuleKind.Limit&&!rule.MetresPerSecond.Value.HasValue)Issue(options.SimulationReadiness?NetworkSeverity.Error:NetworkSeverity.Warning,"UnknownSpeedLimit",rule.Id,"Nieznana wartość ograniczenia prędkości.");
                foreach(var lane in affected)speeds.Add(new CompiledSpeedLimit(rule.Id,lane.i,rule.StationMetres,rule.MetresPerSecond,rule.Kind));
            }
            var pedestrianCrossings=PedestrianCrossings.Analyze(map,issues,options.SimulationReadiness,physicalGeometry);
            var controls=JunctionTraffic.Resolve(map,issues,options.SimulationReadiness,physicalGeometry);var precedence=JunctionTraffic.Precedence(map,controls,conflicts,issues,options.SimulationReadiness);
            var signals=TrafficSignals.Resolve(map,pedestrianCrossings,controls,issues);TrafficSignals.DiagnoseGreens(signals,conflicts,issues);if(signals.Count>0)Issue(options.SimulationReadiness?NetworkSeverity.Error:NetworkSeverity.Warning,"ManualSignalsOnly",map.Id,"Sygnalizacja ma ręczne kolory. Programy i automatyczne sterowanie są odłożone do przygotowania symulacji pojazdów.");
            var speedSections=SpeedRules.Compile(map,lanes,speeds,issues);
            if(lanes.Count==0)Issue(options.SimulationReadiness?NetworkSeverity.Error:NetworkSeverity.Warning,"EmptyNetwork",map.Id,"Brak czynnych pasów w sieci.");
            var sorted=edges.OrderBy(e=>e.From).ThenBy(e=>e.To).ThenBy(e=>e.Kind).ThenBy(e=>e.Source).ToArray();var offsets=new int[nodes.Count+1];foreach(var e in sorted)offsets[e.From+1]++;for(int i=1;i<offsets.Length;i++)offsets[i]+=offsets[i-1];
            var parent=Enumerable.Range(0,nodes.Count).ToArray();int Root(int n){while(parent[n]!=n){parent[n]=parent[parent[n]];n=parent[n];}return n;}
            foreach(var e in sorted){int a=Root(e.From),b=Root(e.To);if(a!=b)parent[b]=a;}
            int components=sorted.SelectMany(e=>new[]{e.From,e.To}).Select(Root).Distinct().Count();if(components>1)Issue(NetworkSeverity.Warning,"DisconnectedComponents",map.Id,$"Sieć ma {components} odłączonych składowych pasów.");
            string hash=Fingerprint(map,options,lanes,nodes,sorted,speeds,movements,conflicts,compiledIslands);
            bool geometryError=issues.Any(i=>i.Severity==NetworkSeverity.Error&&i.Code!="OpenPort"&&i.Code!="EmptyNetwork"&&i.Code!="UnconfiguredPriority"&&i.Code!="StopLineOutsideApproach"&&i.Code!="RoundaboutEntryPriority"&&i.Code!="InvalidCrossing"&&i.Code!="StopLineOnCrossing"&&i.Code!="ManualSignalsOnly"&&i.Code!="InvalidTrafficBoundary");
            var snapshot=geometryError?null:new NetworkSnapshot(map,lanes.ToArray(),nodes.ToArray(),sorted,offsets,speeds.ToArray(),hash,movements.ToArray(),conflicts.ToArray(),compiledIslands.ToArray(),speedSections,controls,precedence,pedestrianCrossings,signals,compiledBoundaries);
            if(snapshot!=null)TrafficBoundaries.Diagnose(snapshot,issues,options.SimulationReadiness);
            return new NetworkCompilation(snapshot,issues,components,snapshot!=null&&lanes.Count>0&&open==0&&!issues.Any(i=>i.Severity==NetworkSeverity.Error));
        }
        private static string Fingerprint(MapDocument map,NetworkCompileOptions options,List<CompiledLane> lanes,List<NetworkNode> nodes,NetworkEdge[] edges,List<CompiledSpeedLimit> speeds,List<CompiledJunctionMovement> movements,List<JunctionConflict> conflicts,List<CompiledJunctionIsland> compiledIslands)
        {
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {
                writer.Write(NetworkSnapshot.CompilerVersion);writer.Write(map.Id.ToString());writer.Write(options.GraphStepMetres);writer.Write(lanes.Count);
                writer.Write(map.Coordinates.ProjectedCrs??"");writer.Write(map.Coordinates.ProjectedOriginMetres.X);writer.Write(map.Coordinates.ProjectedOriginMetres.Y);writer.Write(map.Coordinates.ProjectedOriginMetres.Z);writer.Write(map.Coordinates.VerticalDatum??"");
                var physicalRoads=map.Entities.Values.OfType<Road>().OrderBy(r=>r.Id).ToArray();writer.Write(physicalRoads.Length);foreach(var road in physicalRoads){writer.Write(road.Id.ToString());writer.Write(road.Physical.DeckThickness);writer.Write(road.Physical.RequiredClearance);writer.Write((int)road.Elevation.Interpolation);writer.Write(road.Elevation.Keys.Count);foreach(var key in road.Elevation.Keys){writer.Write(key.Station);writer.Write(key.Height);writer.Write(key.IncomingSlope.HasValue);if(key.IncomingSlope.HasValue)writer.Write(key.IncomingSlope.Value);writer.Write(key.OutgoingSlope.HasValue);if(key.OutgoingSlope.HasValue)writer.Write(key.OutgoingSlope.Value);}}
                foreach(var lane in lanes){writer.Write(lane.RoadId.ToString());writer.Write(lane.LaneId.ToString());writer.Write((int)lane.Direction);writer.Write((int)lane.Kind);writer.Write((int)lane.Access);writer.Write(lane.EntryNode);writer.Write(lane.ExitNode);writer.Write(lane.LengthMetres);writer.Write(lane.Physical.DeckThickness);writer.Write(lane.Physical.RequiredClearance);writer.Write(lane.Geometry.Count);foreach(var p in lane.Geometry){writer.Write(p.X);writer.Write(p.Y);writer.Write(p.Z);}foreach(double s in lane.Stations)writer.Write(s);}
                writer.Write(nodes.Count);foreach(var n in nodes){writer.Write(n.Lane);writer.Write(n.Station);writer.Write(n.Width);writer.Write(n.Point.X);writer.Write(n.Point.Y);writer.Write(n.Point.Z);}
                writer.Write(edges.Length);foreach(var e in edges){writer.Write(e.From);writer.Write(e.To);writer.Write((int)e.Kind);writer.Write(e.Source.ToString());writer.Write((int)e.Access);writer.Write(e.LengthMetres);}
                writer.Write(speeds.Count);foreach(var s in speeds){writer.Write(s.Id.ToString());writer.Write(s.Lane);writer.Write(s.Station);writer.Write((int)s.Kind);writer.Write(s.MetresPerSecond.Value.HasValue);if(s.MetresPerSecond.Value.HasValue)writer.Write(s.MetresPerSecond.Value.Value);writer.Write((int)s.MetresPerSecond.Status);writer.Write(s.MetresPerSecond.Source??"");}
                foreach(var junction in map.Entities.Values.OfType<Junction>().OrderBy(j=>j.Id))
                {writer.Write(junction.Id.ToString());writer.Write(junction.Settings.BoundaryDriven);writer.Write(junction.Controls.Count);foreach(var c in junction.Controls.OrderBy(c=>c.Id)){writer.Write(c.Id.ToString());writer.Write(c.Approach.ToString());writer.Write(c.Lane?.ToString()??"");writer.Write((int)c.Priority);writer.Write(c.StopSetback.HasValue);if(c.StopSetback.HasValue)writer.Write(c.StopSetback.Value);}}
                var boundaries=map.Entities.Values.OfType<TrafficBoundary>().OrderBy(b=>b.Id).ToArray();writer.Write(boundaries.Length);foreach(var b in boundaries){writer.Write(b.Id.ToString());writer.Write(b.RoadId.ToString());writer.Write((int)b.End);writer.Write(b.SourceWeight);writer.Write(b.DestinationWeight);}
                var groups=map.Entities.Values.OfType<SignalGroup>().OrderBy(g=>g.Id).ToArray();writer.Write(groups.Length);foreach(var g in groups){writer.Write(g.Id.ToString());writer.Write((int)g.Kind);}
                var heads=map.Entities.Values.OfType<SignalHead>().OrderBy(h=>h.Id).ToArray();writer.Write(heads.Length);foreach(var h in heads){writer.Write(h.Id.ToString());writer.Write((int)h.Kind);writer.Write(h.Target.ToString());writer.Write(h.Stage);writer.Write(h.Group?.ToString()??"");writer.Write((int)h.Aspect);writer.Write(h.RightArrowPresent);writer.Write(h.RightArrowOn);}
                var crossings=map.Entities.Values.OfType<PedestrianCrossing>().OrderBy(c=>c.Id).ToArray();writer.Write(crossings.Length);foreach(var c in crossings){writer.Write(c.Id.ToString());writer.Write(c.RoadId.ToString());writer.Write(c.Station);writer.Write(c.Width);writer.Write(c.Refuge);}
                writer.Write(movements.Count);foreach(var m in movements){writer.Write(m.JunctionId.ToString());writer.Write(m.Id.ToString());writer.Write((int)m.Turn);writer.Write((int)m.Role);writer.Write(m.Geometry.Count);for(int i=0;i<m.Geometry.Count;i++){var p=m.Geometry[i];writer.Write(p.X);writer.Write(p.Y);writer.Write(p.Z);writer.Write(m.Distances[i]);}}
                writer.Write(conflicts.Count);foreach(var c in conflicts){writer.Write(c.Junction.ToString());writer.Write(c.First.ToString());writer.Write(c.Second.ToString());writer.Write((int)c.Kind);writer.Write(c.Bounds.Min.X);writer.Write(c.Bounds.Min.Z);writer.Write(c.Bounds.Max.X);writer.Write(c.Bounds.Max.Z);writer.Write(c.FirstFrom);writer.Write(c.FirstTo);writer.Write(c.SecondFrom);writer.Write(c.SecondTo);}
                var islands=compiledIslands.OrderBy(i=>i.JunctionId).ThenBy(i=>i.Id).ToArray();writer.Write(islands.Length);
                foreach(var island in islands){writer.Write(island.JunctionId.ToString());writer.Write(island.Id.ToString());writer.Write((int)island.Kind);writer.Write((int)island.Access);writer.Write(island.Height);writer.Write(island.Contours.Count);foreach(var contour in island.Contours){writer.Write(contour.Count);foreach(var p in contour){writer.Write(p.X);writer.Write(p.Y);writer.Write(p.Z);}}}
                var rounds=map.Entities.Values.OfType<Junction>().Where(j=>j.Roundabout!=null).OrderBy(j=>j.Id).ToArray();writer.Write(rounds.Length);
                foreach(var round in rounds)
                {
                    writer.Write(round.Id.ToString());writer.Write(round.Settings.Roundabout.FlushPorts);writer.Write(round.Settings.Roundabout.LaneCount);var shape=round.Settings.Roundabout.Shape;writer.Write(shape.AxisX);writer.Write(shape.AxisZ);writer.Write(shape.Rotation);writer.Write(shape.Squareness);writer.Write(shape.TurboArms);writer.Write(shape.TurboStep);foreach(double value in shape.Radii)writer.Write(value);var transit=round.Settings.Roundabout.TransitCorridor;writer.Write(transit.Enabled);writer.Write(transit.AngleDegrees);writer.Write(transit.WidthMetres);writer.Write(round.Roundabout.LaneChanges.Count);
                    foreach(var rule in round.Roundabout.LaneChanges.OrderBy(c=>c.Id)){writer.Write(rule.Id.ToString());writer.Write(rule.Road.ToString());writer.Write(rule.From.ToString());writer.Write(rule.To.ToString());writer.Write(rule.Enabled);writer.Write(rule.Start);writer.Write(rule.End);}
                    writer.Write(round.Roundabout.Bypasses.Count);foreach(var bypass in round.Roundabout.Bypasses.OrderBy(b=>b.Id)){writer.Write(bypass.Id.ToString());writer.Write(bypass.FromApproach.ToString());writer.Write(bypass.ToApproach.ToString());}
                }
                writer.Flush();using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","").ToLowerInvariant();
            }
        }
    }
}
