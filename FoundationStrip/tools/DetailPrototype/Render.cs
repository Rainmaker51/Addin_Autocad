using System;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.PlottingServices;
using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(DetailRender))]
public static class DetailRender
{
    [CommandMethod("FSMDETAILRENDER")]
    public static void Run()
    {
        var db = Application.DocumentManager.MdiActiveDocument.Database;
        string root = Path.GetDirectoryName(db.Filename);
        try
        {
            using (var tx = db.TransactionManager.StartTransaction())
            {
                var layout = (Layout)tx.GetObject(LayoutManager.Current.GetLayoutId("Model"), OpenMode.ForRead);
                using (var settings = new PlotSettings(layout.ModelType))
                {
                    settings.CopyFrom(layout);
                    var validator = PlotSettingsValidator.Current;
                    var device = validator.GetPlotDeviceList().Cast<string>().First(s => s.IndexOf("PublishToWeb PNG", StringComparison.OrdinalIgnoreCase) >= 0);
                    validator.SetPlotConfigurationName(settings, device, null);
                    validator.RefreshLists(settings);
                    var media = validator.GetCanonicalMediaNameList(settings).Cast<string>().ToArray();
                    File.WriteAllLines(Path.Combine(root, "plot-media.txt"), media);
                    string paper = media.FirstOrDefault(s => s.Contains("1600") && s.Contains("1200")) ?? media.Last();
                    validator.SetCanonicalMediaName(settings, paper);
                    validator.SetPlotType(settings, Autodesk.AutoCAD.DatabaseServices.PlotType.Extents);
                    validator.SetPlotRotation(settings, PlotRotation.Degrees000);
                    validator.SetPlotCentered(settings, true);
                    validator.SetUseStandardScale(settings, true);
                    validator.SetStdScaleType(settings, StdScaleType.ScaleToFit);
                    using (var info = new PlotInfo { Layout = layout.ObjectId, OverrideSettings = settings })
                    using (var check = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled })
                    using (var engine = PlotFactory.CreatePublishEngine())
                    {
                        check.Validate(info);
                        engine.BeginPlot(null, null);
                        engine.BeginDocument(info, db.Filename, null, 1, true, Path.ChangeExtension(db.Filename, ".png"));
                        using (var page = new PlotPageInfo())
                        {
                            engine.BeginPage(page, info, true, null);
                            engine.BeginGenerateGraphics(null);
                            engine.EndGenerateGraphics(null);
                            engine.EndPage(null);
                        }
                        engine.EndDocument(null);
                        engine.EndPlot(null);
                    }
                }
            }
        }
        catch (System.Exception error) { File.WriteAllText(Path.Combine(root, "render-error.txt"), error.ToString()); }
    }
}
