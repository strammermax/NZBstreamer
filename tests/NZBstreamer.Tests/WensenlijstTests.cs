extern alias wensenlijst;
using Wens = wensenlijst::NZBstreamer.Plugins.Wensenlijst.Wens;
using WensAanmaken = wensenlijst::NZBstreamer.Plugins.Wensenlijst.WensAanmaken;
using WensenOpslag = wensenlijst::NZBstreamer.Plugins.Wensenlijst.WensenOpslag;
using WensMatch = wensenlijst::NZBstreamer.Plugins.Wensenlijst.WensMatch;
using WensAutomatisch = wensenlijst::NZBstreamer.Plugins.Wensenlijst.WensAutomatisch;
using WensUpgrade = wensenlijst::NZBstreamer.Plugins.Wensenlijst.WensUpgrade;

namespace NZBstreamer.Tests;

public sealed class WensenlijstTests
{
    [Test]
    public void WensIsPerGebruikerEnTreffersZijnUniek()
    {
        var map=Directory.CreateTempSubdirectory("wensenlijst-").FullName;
        try
        {
            var opslag=new WensenOpslag(map);
            var wens=new WensAanmaken(123,"Dune: Part Two",2024,"film",Resolutie:"1080p");
            var id=opslag.VoegToe(5,wens);
            Assert.That(opslag.VoegToe(5,wens),Is.EqualTo(id));
            Assert.That(opslag.Lijst(6),Is.Empty);
            var opgeslagen=opslag.Lijst(5).Single();
            Assert.That(WensMatch.Past(opgeslagen,"Dune.Part.Two.2024.1080p.WEB-DL"),Is.True);
            Assert.That(opslag.MarkeerTreffer(id,"spot@nieuws"),Is.True);
            Assert.That(opslag.MarkeerTreffer(id,"spot@nieuws"),Is.False);
            Assert.That(opslag.Lijst(5).Single().Gevonden,Is.True);
            opslag.VerwijderGebruiker(5);
            Assert.That(opslag.Lijst(5),Is.Empty);
        }
        finally { Directory.Delete(map,true); }
    }

    [Test]
    public void SerieVolgenSlaatElkeAfleveringEenmaalOp()
    {
        var map=Directory.CreateTempSubdirectory("wensen-volgen-").FullName;
        try
        {
            var opslag=new WensenOpslag(map);var id=opslag.VoegToe(5,new WensAanmaken(null,"The Show",null,"serie"));
            Assert.That(opslag.ZetVolgen(6,id,true),Is.False);
            Assert.That(opslag.ZetVolgen(5,id,true),Is.True);
            Assert.That(opslag.MarkeerAflevering(id,1,2,"s02","The Show S01E02"),Is.True);
            Assert.That(opslag.MarkeerAflevering(id,1,2,"s02","The Show S01E02"),Is.False);
            Assert.That(opslag.Afleveringen(5,id).Single().Aflevering,Is.EqualTo(2));
            Assert.That(opslag.Afleveringen(6,id),Is.Empty);
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(map,true); }
    }

    [Test]
    public void AutomatischDownloadenStaatStandaardUitEnIsPerGebruiker()
    {
        var map=Directory.CreateTempSubdirectory("wensen-auto-").FullName;
        try
        {
            var opslag=new WensenOpslag(map);Assert.That(opslag.Automatisch(7),Is.EqualTo(new WensAutomatisch(false,null)));
            Assert.That(opslag.ZetAutomatisch(7,new WensAutomatisch(true,1080)),Is.True);
            Assert.That(opslag.Automatisch(7),Is.EqualTo(new WensAutomatisch(true,1080)));
            Assert.That(opslag.Automatisch(8),Is.EqualTo(new WensAutomatisch(false,null)));
            Assert.That(opslag.ZetAutomatisch(7,new WensAutomatisch(true,100)),Is.False);
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(map,true);}
    }

    [Test]
    public void UpgradeVervangtBestaandeSpotPasNaGeslaagdeDownload()
    {
        var map=Directory.CreateTempSubdirectory("wens-upgrade-").FullName;
        try
        {
            var opslag=new WensenOpslag(map);var wensId=opslag.VoegToe(7,new WensAanmaken(123,"Voorbeeld",2024,"film"));
            Assert.That(opslag.MarkeerTreffer(wensId,"spot-oud"),Is.True);
            var taak=new WensUpgrade("taak-a",7,wensId,"spot-oud","spot-nieuw","nzb-a","downloaden");
            Assert.That(opslag.StartUpgrade(taak),Is.True);
            Assert.That(opslag.StartUpgrade(taak with { TaakId="taak-dup" }),Is.False);
            Assert.That(opslag.Upgrade(8,"taak-a"),Is.Null);
            opslag.WerkUpgrade(taak,"fout",25,"mislukt");
            Assert.That(opslag.Haal(7,wensId)!.Spot,Is.EqualTo("spot-oud"));
            var tweede=taak with { TaakId="taak-b" };
            Assert.That(opslag.StartUpgrade(tweede),Is.True);
            opslag.WerkUpgrade(tweede,"klaar",100,vervang:true);
            Assert.That(opslag.Haal(7,wensId)!.Spot,Is.EqualTo("spot-nieuw"));
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(map,true);}
    }

    [Test]
    public void GebruikerVerwijderenRuimtOokTakenEnVoorkeurenOp()
    {
        var map=Directory.CreateTempSubdirectory("wens-verwijder-").FullName;
        try
        {
            var opslag=new WensenOpslag(map);var wensId=opslag.VoegToe(7,new WensAanmaken(123,"Voorbeeld",2024,"film"));
            opslag.MarkeerTreffer(wensId,"spot-oud");opslag.ZetAutomatisch(7,new WensAutomatisch(true,null));
            var taak=new WensUpgrade("taak-a",7,wensId,"spot-oud","spot-nieuw","nzb-a","downloaden");opslag.StartUpgrade(taak);
            opslag.VerwijderGebruiker(7);
            opslag.WerkUpgrade(taak,"klaar",100,vervang:true);
            Assert.That(opslag.Haal(7,wensId),Is.Null);
            Assert.That(opslag.Upgrade(7,"taak-a"),Is.Null);
            Assert.That(opslag.Automatisch(7),Is.EqualTo(new WensAutomatisch(false,null)));
        }
        finally{Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();Directory.Delete(map,true);}
    }

    [Test]
    public void SpotMatchtNietOpVervolgtitelOfVerkeerdJaar()
    {
        Assert.That(WensMatch.Past("Dune Part Two 2024 1080p", "film", "Dune", 2024), Is.False);
        Assert.That(WensMatch.Past("Dune 2021 1080p", "film", "Dune", 1984), Is.False);
        Assert.That(WensMatch.Past("The.Show.S01E02.1080p", "serie", "The Show", null), Is.True);
        Assert.That(WensMatch.Past("The Show 2024 1080p", "serie", "The Show", null), Is.False);
    }
}
