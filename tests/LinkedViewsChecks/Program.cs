using System;
using System.Linq;
using RevitFamilyImporter.LinkedViews;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
var common = CommonLinkedViewNames.Find(new[] { new[] { "FloorPlan: ILUM", "FloorPlan: TOMADAS", "ThreeD: ILUM" }, new[] { "FloorPlan: ILUM", "FloorPlan: TOMADAS" } });
Check(common.SequenceEqual(new[] { "FloorPlan: ILUM", "FloorPlan: TOMADAS" }), "Só nomes e tipos comuns devem ser oferecidos.");
Check(CommonLinkedViewNames.Find(new[] { new[] { "A", "A", "B" }, new[] { "A", "B" } }).SequenceEqual(new[] { "B" }), "Nomes ambíguos não devem ser escolhidos automaticamente.");
Check(CommonLinkedViewNames.Find(new[] { new[] { "A" }, Array.Empty<string>() }).Count == 0, "Link sem vistas deve impedir a escolha em grupo.");
Console.WriteLine("Vistas comuns e casos ambíguos verificados.");
