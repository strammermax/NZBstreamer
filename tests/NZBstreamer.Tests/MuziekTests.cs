extern alias muziek;
using MuziekLijst=muziek::MuziekLijst;
using Bestand=muziek::Bestand;

namespace NZBstreamer.Tests;

public sealed class MuziekTests
{
    [Test]
    public void AlbumSorteertNatuurlijkEnHerkentSchijvenEnOnbekendeAudio()
    {
        var lijst=MuziekLijst.Bouw([new("CD2/10-final.flac",30),new("CD1/10.mp3",10),new("CD1/2.mp3",20),new("CD1/cover.jpg",5),new("CD2/3.wma",40)]);
        Assert.That(lijst.Select(x=>x.Naam),Is.EqualTo(["CD1/2.mp3","CD1/10.mp3","CD2/3.wma","CD2/10-final.flac"]));
        Assert.That(MuziekLijst.Schijf(lijst[0].Naam),Is.EqualTo("CD 1"));
        Assert.That(MuziekLijst.Afspeelbaar(lijst[2].Naam),Is.False);
        Assert.That(MuziekLijst.Afspeelbaar(lijst[3].Naam),Is.True);
        Assert.That(MuziekLijst.Titel(lijst[1].Naam),Is.EqualTo("10"));
    }
}
