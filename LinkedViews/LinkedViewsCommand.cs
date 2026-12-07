using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using RevitFamilyImporter.UI;
using RevitView = Autodesk.Revit.DB.View;

namespace RevitFamilyImporter.LinkedViews
{
    internal sealed class LinkedViewOption
    {
        public string UniqueId { get; set; } = "";
        public string Label { get; set; } = "";
    }
    internal sealed class LinkRow : INotifyPropertyChanged
    {
        private bool _selected;
        private LinkedViewOption? _selectedView;
        public event PropertyChangedEventHandler? PropertyChanged;
        public bool Selected { get => _selected; set { if (_selected == value) return; _selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected))); } }
        public ElementId InstanceId { get; set; } = ElementId.InvalidElementId;
        public string Name { get; set; } = "";
        public List<LinkedViewOption> Views { get; set; } = new List<LinkedViewOption>();
        public LinkedViewOption? SelectedView { get => _selectedView; set { if (ReferenceEquals(_selectedView, value)) return; _selectedView = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedView))); } }
        public string Status => Views.Count == 0 ? "Sem vistas disponíveis ou link descarregado" : "";
    }

    internal sealed class RevitLinkSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element element) => element is RevitLinkInstance;
        public bool AllowReference(Reference reference, XYZ point) => false;
    }

    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public sealed class LinkedViewsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
#if REVIT2023
            TaskDialog.Show("Vistas dos Links", "Este comando requer Revit 2024 ou posterior.");
            return Result.Cancelled;
#else
            var uiDocument = data.Application.ActiveUIDocument;
            var doc = uiDocument?.Document;
            if (doc == null) return Result.Cancelled;
            try
            {
                IList<Reference> picked;
                try
                {
                    picked = uiDocument.Selection.PickObjects(ObjectType.Element, new RevitLinkSelectionFilter(),
                        "Selecione as instâncias dos links e clique em Concluir. Pressione Esc para cancelar.");
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
                var selectedLinks = picked.Select(reference => doc.GetElement(reference.ElementId))
                    .OfType<RevitLinkInstance>().GroupBy(link => link.Id).Select(group => group.First()).ToList();
                if (selectedLinks.Count == 0) return Result.Cancelled;
                RevitView activeView = uiDocument.ActiveView;
                if (activeView == null || activeView.IsTemplate) throw new InvalidOperationException("Abra uma vista de projeto para alterar os links.");
                if (activeView.ViewTemplateId != ElementId.InvalidElementId)
                {
                    var template = doc.GetElement(activeView.ViewTemplateId) as RevitView;
                    if (template == null) throw new InvalidOperationException("Não foi possível verificar o template da vista ativa.");
                    if (!template.GetNonControlledTemplateParameterIds().Contains(new ElementId(BuiltInParameter.VIS_GRAPHICS_RVT_LINKS)))
                        throw new InvalidOperationException("O template da vista controla V/G de links. Desmarque essa opção no template antes de alterar o V/G da vista.");
                }
                var rows = new List<LinkRow>();
                var viewsByDocument = new Dictionary<Document, List<LinkedViewOption>>();
                foreach (RevitLinkInstance link in selectedLinks)
                {
                    Document linked = link.GetLinkDocument();
                    var views = new List<LinkedViewOption>();
                    if (linked != null && !viewsByDocument.TryGetValue(linked, out views))
                    {
                        views = new FilteredElementCollector(linked).OfClass(typeof(RevitView)).Cast<RevitView>()
                            .Where(v => !v.IsTemplate && (v is ViewPlan || v is View3D || v is ViewSection))
                            .OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase)
                            .Select(v => new LinkedViewOption { UniqueId = v.UniqueId, Label = v.ViewType + ": " + v.Name }).ToList();
                        viewsByDocument.Add(linked, views);
                    }
                    rows.Add(new LinkRow { InstanceId = link.Id, Name = link.Name + " [ID " + link.Id.IntegerValue + "]", Views = views, Selected = true });
                }
                var window = new LinkedViewsWindow(rows, activeView.Name);
                RevitWindowOwner.Attach(window, data.Application);
                if (window.ShowDialog() != true) return Result.Cancelled;
                if (!activeView.IsValidObject || !uiDocument.ActiveView.Id.Equals(activeView.Id))
                    throw new InvalidOperationException("A vista ativa mudou ou não está mais disponível.");
                var results = new List<string>();
                int success = 0;
                foreach (LinkRow row in rows.Where(r => r.Selected))
                {
                    try
                    {
                        var link = doc.GetElement(row.InstanceId) as RevitLinkInstance;
                        var linked = link?.GetLinkDocument();
                        if (link == null || linked == null) throw new InvalidOperationException("Link descarregado ou removido.");
                        var linkedView = row.SelectedView == null ? null : linked.GetElement(row.SelectedView.UniqueId) as RevitView;
                        if (linkedView == null || linkedView.IsTemplate) throw new InvalidOperationException("A vista vinculada não está mais disponível.");
                        using (var transaction = new Transaction(doc, "Definir vista vinculada"))
                        {
                            if (transaction.Start() != TransactionStatus.Started) throw new InvalidOperationException("Não foi possível iniciar a alteração.");
                            using (RevitLinkGraphicsSettings settings = activeView.GetLinkOverrides(link.Id) ?? new RevitLinkGraphicsSettings())
                            {
                                settings.LinkVisibilityType = LinkVisibility.ByLinkView;
                                settings.LinkedViewId = linkedView.Id;
                                activeView.SetLinkOverrides(link.Id, settings);
                            }
                            if (transaction.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("O Revit não confirmou a alteração.");
                        }
                        success++;
                        results.Add("OK — " + row.Name + " → " + row.SelectedView!.Label);
                    }
                    catch (Exception ex) { results.Add("FALHOU — " + row.Name + ": " + ex.Message); }
                }
                string detail = string.Join("\n", results.Take(20));
                if (results.Count > 20) detail += "\n... e mais " + (results.Count - 20) + " resultado(s).";
                TaskDialog.Show("Vistas dos Links", $"{success} de {results.Count} link(s) alterado(s) na vista '{activeView.Name}'.\n\n" + detail);
                return Result.Succeeded;
            }
            catch (Exception ex) { message = ex.Message; TaskDialog.Show("Vistas dos Links", ex.Message); return Result.Failed; }
#endif
        }
    }
}
