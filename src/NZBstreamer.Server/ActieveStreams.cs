namespace NZBstreamer.Server;

/// <summary>Houdt lopende mediastreams bij en voorkomt dat er nieuwe starten tijdens de korte updateherstart.</summary>
public sealed class ActieveStreams
{
    private int aantal;
    private int updateHerstart;

    public int Aantal => Volatile.Read(ref aantal);
    public bool UpdateHerstart => Volatile.Read(ref updateHerstart) != 0;

    public bool ProbeerStarten()
    {
        if (UpdateHerstart) return false;
        Interlocked.Increment(ref aantal);
        if (!UpdateHerstart) return true;
        Interlocked.Decrement(ref aantal);
        return false;
    }

    public void Stoppen() => Interlocked.Decrement(ref aantal);

    public bool ProbeerUpdateHerstart()
    {
        if (Interlocked.CompareExchange(ref updateHerstart, 1, 0) != 0) return false;
        if (Aantal == 0) return true;
        Volatile.Write(ref updateHerstart, 0);
        return false;
    }

    public void AnnuleerUpdateHerstart() => Volatile.Write(ref updateHerstart, 0);
}
