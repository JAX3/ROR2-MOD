using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ShardOfCorruption.Items
{
    /// <summary>
    /// Builds the Shard of Corruption pickup model at runtime from Unity primitives, matching the
    /// "Blighted Core" icon: a dark core with a glowing eye on each side and four tendrils ending in
    /// glowing nodes. No Unity project or asset bundle needed.
    /// </summary>
    internal static class CorruptionModel
    {
        private static readonly Color CoreColor = new Color(0.16f, 0.06f, 0.27f);   // #2A0F45
        private static readonly Color CoreGlow = new Color(0.48f, 0.21f, 0.84f);    // #7A35D6
        private static readonly Color EyeColor = new Color(1.00f, 0.37f, 0.82f);    // #FF5FD2
        private static readonly Color IrisColor = new Color(0.61f, 0.30f, 1.00f);   // #9B4DFF
        private static readonly Color TendrilColor = new Color(0.42f, 0.17f, 0.72f);// #6A2BB8
        private static readonly Color NodeColor = new Color(0.69f, 0.29f, 1.00f);   // #B04BFF

        private static Shader _shader;

        public static GameObject Create()
        {
            _shader = FindShader();

            // Parent holder is inactive so the template never appears in the world; the model itself is
            // active, so the copies the game instantiates for pickups are visible.
            var holder = new GameObject("ShardOfCorruptionPrefabs");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);

            var root = new GameObject("PickupShardOfCorruption");
            root.transform.SetParent(holder.transform, false);

            var coreMat = MakeMaterial(CoreColor, CoreGlow, 0.6f);
            var irisMat = MakeMaterial(IrisColor, IrisColor, 2.5f);
            var eyeMat = MakeMaterial(EyeColor, EyeColor, 4f);
            var tendrilMat = MakeMaterial(TendrilColor, TendrilColor, 1f);
            var nodeMat = MakeMaterial(NodeColor, NodeColor, 3f);

            // Core
            AddPart(root, PrimitiveType.Sphere, "Core", Vector3.zero, Quaternion.identity, Vector3.one * 0.62f, coreMat);

            // Glowing eye on both faces so it reads while the pickup spins
            foreach (float side in new[] { 1f, -1f })
            {
                AddPart(root, PrimitiveType.Sphere, "Iris", new Vector3(0, 0, 0.22f * side), Quaternion.identity, new Vector3(0.32f, 0.32f, 0.2f), irisMat);
                AddPart(root, PrimitiveType.Sphere, "Eye", new Vector3(0, 0, 0.29f * side), Quaternion.identity, new Vector3(0.17f, 0.17f, 0.1f), eyeMat);
            }

            // Four tendrils out to the corners, each ending in a node
            var directions = new[]
            {
                new Vector3(-1f, 1f, 0f), new Vector3(1f, 1.1f, 0f),
                new Vector3(1.05f, -0.95f, 0f), new Vector3(-1.05f, -1f, 0f),
            };
            foreach (var raw in directions)
            {
                var dir = raw.normalized;
                const float start = 0.25f, end = 0.7f;
                float length = end - start;
                var mid = dir * (start + end) * 0.5f;
                var rot = Quaternion.FromToRotation(Vector3.up, dir);
                // Cylinder primitive is 2 units tall along Y, so Y scale = half the length
                AddPart(root, PrimitiveType.Cylinder, "Tendril", mid, rot, new Vector3(0.07f, length * 0.5f, 0.07f), tendrilMat);
                AddPart(root, PrimitiveType.Sphere, "Node", dir * (end + 0.04f), Quaternion.identity, Vector3.one * 0.16f, nodeMat);
            }

            return root;
        }

        private static void AddPart(GameObject parent, PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>()); // pickups must not block anything
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = rot;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Shader FindShader()
        {
            // The game's own standard shader, so the model is lit like vanilla items
            try
            {
                var shader = Addressables.LoadAssetAsync<Shader>("RoR2/Base/Shaders/HGStandard.shader").WaitForCompletion();
                if (shader != null) return shader;
            }
            catch (System.Exception e)
            {
                Log.Warning($"HGStandard shader not found, using a fallback: {e.Message}");
            }
            return Shader.Find("Hopoo Games/Deferred/Standard") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
        }

        private static Material MakeMaterial(Color color, Color emission, float emissionPower)
        {
            var mat = new Material(_shader);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_EmColor"))
            {
                // HGStandard emission
                mat.SetColor("_EmColor", emission);
                mat.SetFloat("_EmPower", emissionPower);
            }
            else if (mat.HasProperty("_EmissionColor"))
            {
                // Unity Standard emission
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission * emissionPower);
            }
            return mat;
        }
    }
}
