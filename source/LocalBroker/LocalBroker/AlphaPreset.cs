namespace LocalBroker;

internal static class AlphaPreset
{
	internal sealed record Part(string Tpl, int Parent, string Slot, bool FullAuto = false, int? LaserMode = null, bool Sight = false, bool? Folded = null);
}
