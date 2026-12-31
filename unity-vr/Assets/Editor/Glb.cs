using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Reads the models made in Claude 3D Builds (GLB files) into Unity meshes. Only what they use is supported.
public class Glb
{
    [Serializable] class Doc { public Node[] nodes; public MeshDef[] meshes; public Accessor[] accessors; public View[] bufferViews; public Skin[] skins; }
    [Serializable] public class Node { public string name; public int mesh = -1; public float[] translation; public int[] children; }
    [Serializable] class MeshDef { public Primitive[] primitives; }
    [Serializable] class Primitive { public Attr attributes; public int indices = -1; }
    [Serializable] class Attr { public int POSITION = -1, NORMAL = -1, TANGENT = -1, TEXCOORD_0 = -1, COLOR_0 = -1, TEXCOORD_1 = -1, TEXCOORD_2 = -1, JOINTS_0 = -1, WEIGHTS_0 = -1; }
    [Serializable] class Accessor { public int bufferView, byteOffset, componentType, count; public string type; }
    [Serializable] class View { public int byteOffset, byteStride; }
    [Serializable] class Skin { public int[] joints; public int inverseBindMatrices = -1; }

    readonly Doc doc; readonly byte[] data; readonly int start;
    public IEnumerable<Node> Nodes => doc.nodes;

    public Glb(string path)
    {
        data = File.ReadAllBytes(path);
        int length = BitConverter.ToInt32(data, 12);
        doc = JsonUtility.FromJson<Doc>(Encoding.UTF8.GetString(data, 20, length));
        start = 20 + length + 8;
    }

    // Names of the bones, in the order the skin numbers them.
    public string[] Bones() => Array.ConvertAll(doc.skins[0].joints, j => doc.nodes[j].name);

    // Where each joint of the skin is in the resting model.
    public Vector3[] Joints()
    {
        var m = Read(doc.skins[0].inverseBindMatrices, out _);
        return Fill(doc.skins[0].joints.Length, i =>
        {
            float Undo(int c) => -(m[i * 16 + c * 4] * m[i * 16 + 12] + m[i * 16 + c * 4 + 1] * m[i * 16 + 13] + m[i * 16 + c * 4 + 2] * m[i * 16 + 14]);
            return new Vector3(Undo(0), Undo(1), -Undo(2));
        });
    }

    // The number of the bone each bone hangs on, or -1.
    public int[] Parents()
    {
        var j = doc.skins[0].joints;
        return Array.ConvertAll(j, me => Array.FindIndex(j, p => doc.nodes[p].children != null && Array.IndexOf(doc.nodes[p].children, me) >= 0));
    }

    float[] Read(int index, out int width)
    {
        var a = doc.accessors[index]; var v = doc.bufferViews[a.bufferView];
        width = a.type == "SCALAR" ? 1 : a.type == "VEC2" ? 2 : a.type == "VEC3" ? 3 : a.type == "MAT4" ? 16 : 4;
        int size = a.componentType == 5126 || a.componentType == 5125 ? 4 : a.componentType == 5123 ? 2 : 1;
        int step = v.byteStride > 0 ? v.byteStride : width * size, at = start + v.byteOffset + a.byteOffset;
        var o = new float[a.count * width];
        for (int i = 0; i < a.count; i++)
            for (int k = 0; k < width; k++)
            {
                int p = at + i * step + k * size;
                o[i * width + k] = a.componentType switch { 5126 => BitConverter.ToSingle(data, p), 5125 => BitConverter.ToUInt32(data, p), 5123 => BitConverter.ToUInt16(data, p), _ => data[p] };
            }
        return o;
    }

    public Vector3 Place(Node n) => n.translation is { Length: 3 } t ? new Vector3(t[0], t[1], -t[2]) : Vector3.zero;

    // The model is right-handed and Unity is not, so z and the triangle order are flipped.
    public Mesh Build(Node n)
    {
        var p = doc.meshes[n.mesh].primitives[0]; var a = p.attributes;
        var f = Read(a.POSITION, out _); int count = f.Length / 3;
        var mesh = new Mesh { name = n.name, indexFormat = count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.vertices = Fill(count, i => new Vector3(f[i * 3], f[i * 3 + 1], -f[i * 3 + 2]));
        if (a.NORMAL >= 0) { var g = Read(a.NORMAL, out _); mesh.normals = Fill(count, i => new Vector3(g[i * 3], g[i * 3 + 1], -g[i * 3 + 2])); }
        if (a.TANGENT >= 0) { var g = Read(a.TANGENT, out _); mesh.tangents = Fill(count, i => new Vector4(g[i * 4], g[i * 4 + 1], -g[i * 4 + 2], -g[i * 4 + 3])); }
        if (a.TEXCOORD_0 >= 0) { var g = Read(a.TEXCOORD_0, out _); mesh.uv = Fill(count, i => new Vector2(g[i * 2], 1 - g[i * 2 + 1])); }
        if (a.COLOR_0 >= 0)
        {
            var g = Read(a.COLOR_0, out int w); float top = doc.accessors[a.COLOR_0].componentType switch { 5123 => 65535f, 5121 => 255f, _ => 1f };
            mesh.colors32 = Fill(count, i => (Color32)new Color(g[i * w] / top, g[i * w + 1] / top, g[i * w + 2] / top, 1));
        }
        if (a.TEXCOORD_2 >= 0) // baked light: moon and sky in xyz, lamps in w
        {
            var g = Read(a.TEXCOORD_1, out _); var h = Read(a.TEXCOORD_2, out _);
            mesh.SetUVs(1, Fill(count, i => new Vector4(g[i * 2], 1 - g[i * 2 + 1], h[i * 2], 1 - h[i * 2 + 1])));
        }
        if (a.JOINTS_0 >= 0)
        {
            var j = Read(a.JOINTS_0, out _); var w = Read(a.WEIGHTS_0, out _);
            float top = doc.accessors[a.WEIGHTS_0].componentType switch { 5123 => 65535f, 5121 => 255f, _ => 1f };
            mesh.boneWeights = Fill(count, i => new BoneWeight
            {
                boneIndex0 = (int)j[i * 4], boneIndex1 = (int)j[i * 4 + 1], boneIndex2 = (int)j[i * 4 + 2], boneIndex3 = (int)j[i * 4 + 3],
                weight0 = w[i * 4] / top, weight1 = w[i * 4 + 1] / top, weight2 = w[i * 4 + 2] / top, weight3 = w[i * 4 + 3] / top
            });
        }
        var t = Array.ConvertAll(Read(p.indices, out _), x => (int)x);
        for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
        mesh.triangles = t;
        mesh.RecalculateBounds();
        return mesh;
    }

    static T[] Fill<T>(int n, Func<int, T> make) { var o = new T[n]; for (int i = 0; i < n; i++) o[i] = make(i); return o; }
}
