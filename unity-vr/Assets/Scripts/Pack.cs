using System;
using System.Collections.Generic;
using System.Text;

// Reads a list of named arrays of numbers, as model-src/burst/export.py writes them.
public class Pack
{
    public class Table { public string text; public int[] size; public float[] f; public int[] i; public short[] h; public int Rows => size[0]; public int Wide => size.Length > 1 ? size[1] : 1; }
    readonly Dictionary<string, Table> all = new Dictionary<string, Table>();
    public Table this[string name] => all[name];
    public bool Has(string name) => all.ContainsKey(name);

    public Pack(byte[] data)
    {
        if (Encoding.ASCII.GetString(data, 0, 4) != "PACK") throw new Exception("not a pack");
        int at = 8;
        for (int n = BitConverter.ToInt32(data, 4); n > 0; n--)
        {
            string name = Encoding.ASCII.GetString(data, at + 1, data[at]); at += 1 + data[at];
            int kind = data[at++], rank = data[at++], count = 1;
            var t = new Table { size = new int[rank] };
            for (int k = 0; k < rank; k++, at += 4) count *= t.size[k] = BitConverter.ToInt32(data, at);
            if (kind == 3) { t.text = Encoding.UTF8.GetString(data, at, count); at += count; all[name] = t; continue; }
            int bytes = count * (kind == 2 ? 2 : 4);
            Array to = kind == 0 ? t.f = new float[count] : kind == 1 ? t.i = new int[count] : t.h = new short[count];
            Buffer.BlockCopy(data, at, to, 0, bytes); at += bytes;
            all[name] = t;
        }
    }
}
