using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // Finds the mouth shapes of a head. Heads come from several artists, and the names differ a little.
    static class FaceShapes
    {
        static readonly Dictionary<string,string[]> also=new(){{"mouthaaa",new[]{"visemeaa","jawopen"}},{"mouthooo",new[]{"visemeuw","mouthpucker"}}};
        static string Key(string name)
        {
            int dot=name.LastIndexOf('.');if(dot>=0&&dot<name.Length-1)name=name.Substring(dot+1);
            return name.Replace("_","").Replace(" ","").Replace("-","").ToLowerInvariant();
        }
        internal static List<int> Resolve(Mesh mesh,string shape)
        {
            var found=new List<int>();if(!mesh)return found;
            int n=mesh.blendShapeCount;string key=Key(shape);
            for(int i=0;i<n;i++)if(mesh.GetBlendShapeName(i)==shape){found.Add(i);return found;}
            for(int i=0;i<n;i++)if(Key(mesh.GetBlendShapeName(i))==key)found.Add(i);
            if(found.Count==0&&also.TryGetValue(key,out var names))
                foreach(var other in names)for(int i=0;i<n;i++)if(Key(mesh.GetBlendShapeName(i))==other){found.Add(i);return found;}
            return found;
        }
    }
}
