using Sites.Server;

namespace Koken.Server;

/// <summary>What sets Koken ("Kokkerellen" to visitors) apart for the shared server code (src/Shared/Sites.Server). Everything the app
/// loads comes from the site itself, so its content security policy names no other host.</summary>
public static class KokenSite
{
    public static readonly Site Site = new("koken", "Kokkerellen", "proeven-thuis", SecurityHeaders.Policy());
}
