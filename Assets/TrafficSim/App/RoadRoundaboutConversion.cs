using System;
using TrafficSim.Network;
using UnityEngine;

namespace TrafficSim.App
{
    public sealed partial class RoadEditingTool
    {
        private Junction conversionSource;
        private JunctionEditPlan conversionPlan;
        private long conversionResult=-1;
        public bool HasRoundaboutConversion=>conversionSource!=null;
        public RoundaboutSettings RoundaboutConversionSettings { get; private set; }
        public bool RoundaboutConversionAssist { get; private set; }=true;
        public long RoundaboutConversionVersion { get; private set; }
        public bool CanApplyRoundaboutConversion=>conversionPlan!=null&&validator.CanCommit(app.Document);
        public bool PreviewRoundaboutConversion(RoundaboutSettings settings,bool assist=true)
        {
            var source=SelectedJunction;if(source==null||source.Roundabout!=null){Status="Zaznacz zwykłe skrzyżowanie.";return false;}
            Cancel();conversionSource=source;RoundaboutConversionSettings=settings;RoundaboutConversionAssist=assist;baseDocument=app.Document;var document=app.Document;
            validator.Request(document,ct=>RoadBuildProposal.JunctionEdit(document,()=>RoundaboutConversion.Plan(document,source,settings,assist,ct),ct),Time.unscaledTimeAsDouble);
            rendering.ShowJunctionPreview(JunctionDocking.RejectedMove(document,source,"Obliczanie konwersji…"));rendering.MarkPreviewPending();
            Status=PreviewDiagnostic="Obliczanie konwersji… Mapa jeszcze nie została zmieniona. Esc anuluje.";RoundaboutConversionVersion++;return true;
        }
        public bool ApplyRoundaboutConversion()
        {
            if(!CanApplyRoundaboutConversion){Status="Najpierw poczekaj na poprawny podgląd konwersji.";return false;}
            return PublishJunctionEdit(conversionPlan,"Przekształć skrzyżowanie w rondo");
        }
        public void CancelRoundaboutConversion(){Cancel();Status="Anulowano konwersję; mapa pozostaje bez zmian.";}
        private void UpdateRoundaboutConversion()
        {
            validator.Tick(Time.unscaledTimeAsDouble,app.Document);
            if(validator.ResultGeneration==conversionResult||validator.State==RoadPreviewState.Pending)return;
            conversionResult=validator.ResultGeneration;conversionPlan=null;
            if(validator.State==RoadPreviewState.Valid)
            {conversionPlan=validator.Result.Junctions;rendering.ShowJunctionEditPreview(conversionPlan);Status=PreviewDiagnostic=conversionPlan.Summary+" Zatwierdź lub anuluj w panelu.";}
            else if(validator.State==RoadPreviewState.Invalid)
            {
                string error=validator.Failure?.Message??validator.Result?.Error??"Nie można przekształcić węzła.";
                if(validator.Failure!=null)Debug.LogException(validator.Failure,this);
                rendering.ShowJunctionPreview(JunctionDocking.RejectedMove(app.Document,conversionSource,error));Status=PreviewDiagnostic=error;
            }
            RoundaboutConversionVersion++;
        }
    }
}
