using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The ranks of the game. The owner gives them in the menu of Owner.cs. The list of who has which is kept in the owner's own public
// data, where nobody else can write, and every host reads it there, see Online.cs. What a rank may do to others is decided by the
// host (Net.Obey): nobody can do anything to somebody of the same or a higher rank.
public static class Ranks
{
    public const byte None = 0, Creator = 1, Moderator = 2, Admin = 3, Owner = 4;
    public static readonly byte[] Given = { Admin, Moderator, Creator }; // the ones the owner can give
    static readonly string[] titles = { "", "CONTENT CREATOR", "MODERATOR", "ADMIN", "OWNER" };
    static readonly Color[] colors = { Color.white, new Color(0.78f, 0.42f, 1), new Color(0.30f, 0.72f, 1), new Color(1, 0.55f, 0.08f), new Color(1, 0.10f, 0.07f) };
    public static string Title(byte rank) => rank < titles.Length ? titles[rank] : "";
    public static Color Paint(byte rank) => rank < colors.Length ? colors[rank] : Color.white;

    // What a rank can order from the host, see Net.Obey.
    public static bool May(byte rank, byte what) => rank switch
    {
        Owner => true, // and only the owner can call the goo of the tunnels, Net.Pour
        Admin => what is Net.Bring or Net.Freeze or Net.Mimic or Net.Monster or Net.Yell or Net.Be or Net.Kick or Net.Ban or Net.Hour,
        Moderator => what is Net.Bring or Net.Freeze or Net.Kick,
        Creator => what is Net.Hour,
        _ => false
    };

    // What a rank can switch on for itself.
    static readonly string[] film = { "FLY", "SPEED", "NO WALLS", "INVISIBLE" }, watch = { "FLY", "INVISIBLE", "SEE NAMES", "NO MIMIC" };
    public static bool Has(byte rank, string power) => rank >= Admin || rank == Moderator && watch.Contains(power) || rank == Creator && film.Contains(power);

    // The list as it is saved: "id:rank id:rank". Whatever is not one of the ranks that can be given is left out, so nobody becomes the owner through it.
    public static Dictionary<string, byte> Read(string text)
    {
        var list = new Dictionary<string, byte>();
        foreach (string one in (text ?? "").Split(' '))
        {
            int i = one.LastIndexOf(':');
            if (i > 0 && byte.TryParse(one.Substring(i + 1), out byte rank) && Given.Contains(rank)) list[one.Substring(0, i)] = rank;
        }
        return list;
    }
    public static string Write(Dictionary<string, byte> list) => string.Join(" ", list.Select(x => x.Key + ":" + x.Value));
}
