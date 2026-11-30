/// <summary>A pickup accepts collection once; the legacy callback remains available.</summary>
public interface CollectableItems
{
    bool TryCollect();
    void Collector();
}
