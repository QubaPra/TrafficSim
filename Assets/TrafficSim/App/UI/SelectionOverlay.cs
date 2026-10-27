using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace TrafficSim.App
{
    internal sealed class SelectionOverlay : VisualElement
    {
        private IReadOnlyList<Vector2> points;
        private int previousCount;
        public SelectionOverlay()
        {
            pickingMode=PickingMode.Ignore;AddToClassList("selection-overlay");
            generateVisualContent+=Draw;
        }
        public void SetPoints(IReadOnlyList<Vector2> value)
        {bool repaint=previousCount>0||value?.Count>0;points=value;previousCount=value?.Count??0;if(repaint)MarkDirtyRepaint();}
        private void Draw(MeshGenerationContext context)
        {
            if(points==null||points.Count<2||panel==null)return;
            var painter=context.painter2D;painter.BeginPath();
            for(int i=0;i<points.Count;i++)
            {var p=RuntimePanelUtils.ScreenToPanel(panel,new Vector2(points[i].x,Screen.height-points[i].y));if(i==0)painter.MoveTo(p);else painter.LineTo(p);}
            if(points.Count>2){painter.ClosePath();painter.fillColor=new Color(0.2f,0.75f,1,0.12f);painter.Fill(FillRule.OddEven);}
            painter.lineWidth=2;painter.strokeColor=new Color(0.35f,0.85f,1);painter.Stroke();
        }
    }
}
