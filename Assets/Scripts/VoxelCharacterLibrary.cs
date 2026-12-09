using System;
using UnityEngine;

public sealed class VoxelCharacterLibrary : ScriptableObject
{
    [Serializable]
    public sealed class Appearance
    {
        public int key;
        public Mesh[] meshes;
        public Material material;
    }

    public Appearance[] appearances = Array.Empty<Appearance>();

    public Appearance Find(int key)
    {
        foreach (var appearance in appearances)
            if (appearance.key == key) return appearance;
        return null;
    }
}
