// One-shot helper: if Builds/run_make.txt exists when Unity reloads scripts, delete it and run
// Embr > Holiday > Make First Ave Christmas once (Builds/run_survey.txt: Survey for the Lodge; Builds/run_harvest.txt: Harvest Props; Builds/run_wires.txt: Survey Wires and Breakable Walls; Builds/run_surf.txt: Make Surf Maps). Does nothing otherwise. Lets Claude start a build
// from outside the editor; safe to delete.
#if UNITY_EDITOR
using System.IO;
using UnityEditor;

[InitializeOnLoad]
static class HolidayAutoRun
{
    const string Trigger = "Builds/run_make.txt";
    const string SurveyTrigger = "Builds/run_survey.txt";
    const string HarvestTrigger = "Builds/run_harvest.txt";
    const string FacingTrigger = "Builds/run_facing.txt";
    const string WiresTrigger = "Builds/run_wires.txt";
    const string SurfTrigger = "Builds/run_surf.txt";

    static HolidayAutoRun()
    {
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(SurveyTrigger))
            {
                File.Delete(SurveyTrigger);
                UnityEngine.Debug.Log("[Holiday] Survey trigger found: running Survey for the Lodge.");
                HolidayLodgeSurvey.Run();
                return;
            }
            if (File.Exists(SurfTrigger))
            {
                File.Delete(SurfTrigger);
                UnityEngine.Debug.Log("[Holiday] Surf trigger found: building the L2EmbrSurf maps.");
                HolidayMapTools.MakeSurf();
                return;
            }
            if (File.Exists(WiresTrigger))
            {
                File.Delete(WiresTrigger);
                UnityEngine.Debug.Log("[Holiday] Wires trigger found: surveying switches, wires and breakable walls.");
                HolidayWireSurvey.Run();
                return;
            }
            if (File.Exists(FacingTrigger))
            {
                File.Delete(FacingTrigger);
                UnityEngine.Debug.Log("[Holiday] Facing trigger found: surveying prop facing in the stock maps.");
                HolidayPropHarvest.RunFacing();
                return;
            }
            if (File.Exists(HarvestTrigger))
            {
                File.Delete(HarvestTrigger);
                UnityEngine.Debug.Log("[Holiday] Harvest trigger found: harvesting props from the stock maps.");
                HolidayPropHarvest.Run();
                return;
            }
            if (!File.Exists(Trigger)) return;
            File.Delete(Trigger);
            UnityEngine.Debug.Log("[Holiday] Trigger file found: running Make First Ave Christmas.");
            HolidayMapTools.MakeAndBuild();
        };
    }
}
#endif
