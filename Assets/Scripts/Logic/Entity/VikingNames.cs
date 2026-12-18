using System;
using System.Collections.Generic;

namespace Game.Logic
{
    public static class VikingNames
    {
        // Mythic Harmonies, Viking names printable list, Name column.
        public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[]
        {
            // Men
            "Ari", "Arnbjörn", "Arne", "Asbjorn", "Asgeir", "Asmund", "Atli",
            "Audun", "Bersi", "Bjarki", "Bjarni", "Bjorn", "Bodvar", "Brand",
            "Brynjolf", "Egil", "Eilif", "Einar", "Eindride", "Erik", "Erland",
            "Erling", "Eyvind", "Finn", "Floki", "Gamli", "Gaut", "Geir",
            "Gest", "Gisli", "Grim", "Gudbrand", "Gudmund", "Gunnar", "Hakon",
            "Halfdan", "Hall", "Hallbjorn", "Hallfred", "Harald", "Hastein", "Havard",
            "Helgi", "Heming", "Herjolf", "Hjalti", "Hjorleif", "Hrafn", "Hring",
            "Hroald", "Hroar", "Hrolf", "Hrut", "Hoskuld", "Illugi", "Ingolf",
            "Ingvar", "Isleif", "Ivar", "Kari", "Ketil", "Ketilbjorn", "Kjartan",
            "Knut", "Kol", "Kolbein", "Leif", "Magnus", "Mord", "Njal",
            "Odd", "Olaf", "Orm", "Orn", "Ottar", "Ragnar", "Ref",
            "Runolf", "Sigfus", "Sighvat", "Sigmund", "Sigtrygg", "Sigurd", "Skeggi",
            "Skuli", "Snorri", "Stein", "Steinar", "Sturla", "Styrbjorn", "Sumarlidi",
            "Svein", "Toki", "Trygve", "Ulf", "Ulfar", "Vagn", "Valdemar",
            "Vegeir", "Vigfus", "Thorarin", "Thorbjorn", "Thord", "Thorfinn", "Thorgeir",
            "Thorgils", "Thorhall", "Thorir", "Thorkel", "Thorleif", "Thormod", "Thorstein",
            "Thorvald", "Thorvard", "Thrand",
            // Women
            "Asdis", "Asgerd", "Ashild", "Aslaug", "Asta", "Astrid", "Aud",
            "Bera", "Bergthora", "Birna", "Bothild", "Dagny", "Dis", "Eydis",
            "Finna", "Freydis", "Frida", "Geirhild", "Gerd", "Groa", "Gudny",
            "Gudrid", "Gudrun", "Gunnhild", "Gyda", "Halla", "Hallbera", "Halldora",
            "Hallgerd", "Hallveig", "Helga", "Herdis", "Hervor", "Hild", "Hlif",
            "Hrefna", "Inga", "Ingibjorg", "Ingirid", "Ingunn", "Jorunn", "Katla",
            "Kolfinna", "Ljufa", "Melkorka", "Oddny", "Olof", "Ragnhild", "Rannveig",
            "Saeunn", "Sigrid", "Signy", "Sigrun", "Snaefrid", "Solveig", "Steinunn",
            "Svanhild", "Thjodhild", "Thora", "Thordis", "Thorgerd", "Thorhild", "Thorunn",
            "Thurid", "Tofa", "Unn", "Valdis", "Valgerd", "Vigdis", "Yrsa",
            "Aesa", "Olrun",
        });
    }
}
