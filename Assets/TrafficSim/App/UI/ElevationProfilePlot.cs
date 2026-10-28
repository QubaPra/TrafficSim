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
        private Road road;private AlignmentTable axis;private double length,minY,maxY;
        public ElevationProfilePlot()
        {
            name="elevationPlot";pickingMode=PickingMode.Ignore;style.height=110;style.marginTop=6;style.marginBottom=6;
            tooltip="Podgląd zastosowanego profilu wysokości. Kształt i poziomy zmienisz w polach panelu.";generateVisualContent+=Draw;
        }
        public void Set(Road source)
        {
            if(ReferenceEquals(road,source))return;road=source;axis=AlignmentTable.Build(source.Alignment,source.Elevation);length=axis.Length;
            minY=Math.Min(0,axis.Samples.Min(s=>s.Point.Y))-1;maxY=Math.Max(minY+10,axis.Samples.Max(s=>s.Point.Y)+1);MarkDirtyRepaint();
        }
        private Vector2 Position(double s,double y)=>new Vector2(12+(float)(s/length)*Math.Max(1,contentRect.width-24),contentRect.height-12-(float)((y-minY)/(maxY-minY))*Math.Max(1,contentRect.height-24));
        private void Draw(MeshGenerationContext context)
        {
            if(axis==null||length<=0||contentRect.width<30)return;var p=context.painter2D;p.lineWidth=1;p.strokeColor=new Color(0.3f,0.4f,0.44f);p.BeginPath();
            for(int i=0;i<=4;i++){p.MoveTo(Position(length*i/4,minY));p.LineTo(Position(length*i/4,maxY));}p.MoveTo(Position(0,0));p.LineTo(Position(length,0));p.Stroke();
            p.strokeColor=new Color(0.3f,0.85f,1);p.lineWidth=2;p.BeginPath();for(int i=0;i<=128;i++){double s=length*i/128;var v=Position(s,axis.PointAt(axis.ParameterAtStation(s)).Y);if(i==0)p.MoveTo(v);else p.LineTo(v);}p.Stroke();
        }
    }
}
