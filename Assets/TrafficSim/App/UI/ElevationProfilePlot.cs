using System;
using System.Linq;
using TrafficSim.Geometry;
using TrafficSim.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    /// <summary>Read-only preview of the applied vertical profile.</summary>
    internal sealed class ElevationProfilePlot : VisualElement
    {
        private Road road;private AlignmentTable axis;private RoadSupports supports;private System.Collections.Generic.IReadOnlyList<ProfileObstacle> obstacles=Array.Empty<ProfileObstacle>();private double length,minY,maxY;
        public ElevationProfilePlot()
        {
            name="elevationPlot";pickingMode=PickingMode.Ignore;style.height=110;style.marginTop=6;style.marginBottom=6;
            tooltip="Przekrój po osi drogi: błękit — droga, szary — podpory i przecinane pomosty, pomarańczowy — wymagana przestrzeń nad inną drogą. To podgląd osi; walidacja prześwitu obejmuje całą szerokość.";generateVisualContent+=Draw;
        }
        public void Set(Road source,RoadSupports data)
        {
            if(ReferenceEquals(road,source)&&ReferenceEquals(supports,data))return;road=source;supports=data;obstacles=data?.Section(source.Id)??Array.Empty<ProfileObstacle>();axis=AlignmentTable.Build(source.Alignment,source.Elevation);length=axis.Length;
            minY=Math.Min(0,axis.Samples.Min(s=>s.Point.Y))-1;maxY=Math.Max(minY+10,axis.Samples.Max(s=>s.Point.Y)+1);if(obstacles.Count>0){minY=Math.Min(minY,obstacles.Min(o=>Math.Min(o.FromHeight,o.ToHeight)-o.Thickness)-1);maxY=Math.Max(maxY,obstacles.Max(o=>Math.Max(o.FromHeight,o.ToHeight)+o.Clearance)+1);}MarkDirtyRepaint();
        }
        private Vector2 Position(double s,double y)=>new Vector2(12+(float)(s/length)*Math.Max(1,contentRect.width-24),contentRect.height-12-(float)((y-minY)/(maxY-minY))*Math.Max(1,contentRect.height-24));
        private void Draw(MeshGenerationContext context)
        {
            if(axis==null||length<=0||contentRect.width<30)return;var p=context.painter2D;p.lineWidth=1;p.strokeColor=new Color(0.3f,0.4f,0.44f);p.BeginPath();
            for(int i=0;i<=4;i++){p.MoveTo(Position(length*i/4,minY));p.LineTo(Position(length*i/4,maxY));}p.MoveTo(Position(0,0));p.LineTo(Position(length,0));p.Stroke();
            foreach(var o in obstacles)
            {
                p.fillColor=new Color(0.6f,0.65f,0.7f,0.6f);p.BeginPath();p.MoveTo(Position(o.From,o.FromHeight));p.LineTo(Position(o.To,o.ToHeight));p.LineTo(Position(o.To,o.ToHeight-o.Thickness));p.LineTo(Position(o.From,o.FromHeight-o.Thickness));p.ClosePath();p.Fill();
                p.strokeColor=new Color(1,0.65f,0.2f,0.7f);p.lineWidth=1;p.BeginPath();p.MoveTo(Position(o.From,o.FromHeight+o.Clearance));p.LineTo(Position(o.To,o.ToHeight+o.Clearance));p.Stroke();
            }
            foreach(var row in supports?.Rows.Where(r=>r.Owner==road.Id)??Enumerable.Empty<SupportRow>())
            {p.strokeColor=new Color(0.65f,0.7f,0.7f);p.lineWidth=2;p.BeginPath();p.MoveTo(Position(row.Station,row.Solids.Min(b=>b.Bottom)));p.LineTo(Position(row.Station,row.Solids.Max(b=>b.Top)));p.Stroke();}
            p.strokeColor=new Color(0.3f,0.85f,1);p.lineWidth=2;p.BeginPath();for(int i=0;i<=128;i++){double s=length*i/128;var v=Position(s,axis.PointAt(axis.ParameterAtStation(s)).Y);if(i==0)p.MoveTo(v);else p.LineTo(v);}p.Stroke();
        }
    }
}
