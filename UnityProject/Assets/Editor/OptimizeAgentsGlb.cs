using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class OptimizeAgentsGlb
{
    const string GlbDir = "Assets/Resources/Agents/GLB";
    const string OutRoot = "Assets/Agents/GLB_Optimized";
    const string ArchiveGlb = "Assets/Archive/Agents_GLB_Source";
    const string ArchiveLegacy = "Assets/Archive/Agents_Legacy";
    const string ArchiveWeapons = "Assets/Archive/Weapons_Legacy";

    [MenuItem("NeonArena/Otimizar Agentes GLB (WebGL)")]
    public static void Run()
    {
        EnsureDir(OutRoot);
        EnsureDir(ArchiveGlb);
        EnsureDir(ArchiveLegacy);
        EnsureDir(ArchiveWeapons);

        string[] glbGuids = AssetDatabase.FindAssets("", new[] { GlbDir });
        var glbPaths = new HashSet<string>();
        foreach (string g in glbGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)) glbPaths.Add(p);
        }

        int count = 0;
        foreach (string glbPath in glbPaths)
        {
            string agentName = Path.GetFileNameWithoutExtension(glbPath);
            ProcessAgentGlb(glbPath, agentName);
            count++;
        }

        // Move legacy FBXs (keep Anims.fbx!) and legacy Textures out of Resources/Agents
        foreach (string file in Directory.GetFiles("Assets/Resources/Agents", "*.fbx"))
        {
            string norm = file.Replace('\\', '/');
            if (norm.EndsWith("/Anims.fbx", StringComparison.OrdinalIgnoreCase)) continue;
            string dst = ArchiveLegacy + "/" + Path.GetFileName(norm);
            MoveIfNeeded(norm, dst);
        }
        if (AssetDatabase.IsValidFolder("Assets/Resources/Agents/Textures"))
            MoveIfNeeded("Assets/Resources/Agents/Textures", ArchiveLegacy + "/Textures");

        // Move unused Weapons.fbx out of Resources/Weapons
        if (File.Exists("Assets/Resources/Weapons/Weapons.fbx"))
            MoveIfNeeded("Assets/Resources/Weapons/Weapons.fbx", ArchiveWeapons + "/Weapons.fbx");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"OptimizeAgentsGlb: processados {count} agentes GLB e limpos assets legados de Resources.");
        File.WriteAllText("Logs/optimize_glb.txt", $"OK count={count}\n");
    }

    public static void ReimportWebAssets()
    {
        string[] dirs = {
            "Assets/Resources/Tex",
            "Assets/Resources/Weapons",
            "Assets/Resources/Hands",
            "Assets/Resources/Sfx",
            "Assets/Resources/Agents/Portraits"
        };
        foreach (string d in dirs)
        {
            if (AssetDatabase.IsValidFolder(d))
                AssetDatabase.ImportAsset(d, ImportAssetOptions.ImportRecursive);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("ReimportWebAssets concluido.");
    }

    static void ProcessAgentGlb(string glbPath, string agentName)
    {
        GameObject srcRoot = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
        if (srcRoot == null)
        {
            Debug.LogError("Nao foi possivel carregar GLB: " + glbPath);
            return;
        }

        string agentOut = OutRoot + "/" + agentName;
        string texOut = agentOut + "/Textures";
        EnsureDir(agentOut);
        EnsureDir(texOut);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(srcRoot);
        if (PrefabUtility.IsPartOfAnyPrefab(instance))
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        var exportedTex = new Dictionary<Texture2D, string>();
        var clonedMats = new Dictionary<Material, Material>();
        var clonedMeshes = new Dictionary<Mesh, Mesh>();

        int meshIdx = 0;
        foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh != null)
                smr.sharedMesh = CloneAndSaveMesh(smr.sharedMesh, agentOut + "/" + agentName + "_Mesh" + (meshIdx++) + ".asset", clonedMeshes);
            smr.sharedMaterials = CloneAndSaveMaterials(smr.sharedMaterials, agentName, agentOut, texOut, exportedTex, clonedMats);
        }
        foreach (MeshFilter mf in instance.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null)
                mf.sharedMesh = CloneAndSaveMesh(mf.sharedMesh, agentOut + "/" + agentName + "_Mesh" + (meshIdx++) + ".asset", clonedMeshes);
        }
        foreach (MeshRenderer mr in instance.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.sharedMaterials = CloneAndSaveMaterials(mr.sharedMaterials, agentName, agentOut, texOut, exportedTex, clonedMats);
        }

        // Remove temporary prefab asset if exists, then save new prefab at Resources/Agents/GLB/<AgentName>.prefab
        string prefabPath = GlbDir + "/" + agentName + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        UnityEngine.Object.DestroyImmediate(instance);

        // Move source .glb out of Resources
        string archivePath = ArchiveGlb + "/" + agentName + ".glb";
        MoveIfNeeded(glbPath, archivePath);
    }

    static Mesh CloneAndSaveMesh(Mesh src, string dstPath, Dictionary<Mesh, Mesh> cache)
    {
        if (cache.TryGetValue(src, out Mesh existing)) return existing;
        Mesh copy = UnityEngine.Object.Instantiate(src);
        copy.name = src.name;
        MeshUtility.SetMeshCompression(copy, ModelImporterMeshCompression.Medium);
        if (AssetDatabase.LoadAssetAtPath<Mesh>(dstPath) != null) AssetDatabase.DeleteAsset(dstPath);
        AssetDatabase.CreateAsset(copy, dstPath);
        cache[src] = copy;
        return copy;
    }

    static Material[] CloneAndSaveMaterials(
        Material[] srcMats, string agentName, string agentOut, string texOut,
        Dictionary<Texture2D, string> exportedTex, Dictionary<Material, Material> matCache)
    {
        Material[] res = new Material[srcMats.Length];
        for (int i = 0; i < srcMats.Length; i++)
        {
            Material src = srcMats[i];
            if (src == null) continue;
            if (matCache.TryGetValue(src, out Material cached)) { res[i] = cached; continue; }

            Material copy = new Material(src);
            copy.name = agentName + "_Mat_" + matCache.Count;

            string[] texProps = copy.GetTexturePropertyNames();
            foreach (string prop in texProps)
            {
                Texture t = copy.GetTexture(prop);
                if (!(t is Texture2D t2d)) continue;

                string propLower = prop.ToLowerInvariant();
                bool isNormal = propLower.Contains("normal") || propLower.Contains("bump");
                // Sem normal map nos agentes: depois da importacao para WebGL o normal map deixava
                // manchas azul/pretas no rosto (parecia um buraco na cabeca). O agente fica bem sem ele.
                if (isNormal) { copy.SetTexture(prop, null); continue; }
                bool isSrgb = !isNormal && (propLower.Contains("basecolor") || propLower.Contains("albedo") || propLower.Contains("maintex") || propLower.Contains("emissive"));

                if (!exportedTex.TryGetValue(t2d, out string texPath))
                {
                    string role = isNormal ? "normal" : (isSrgb ? "albedo" : "mask");
                    string safeName = string.IsNullOrEmpty(t2d.name) ? ("tex_" + exportedTex.Count) : t2d.name;
                    texPath = texOut + "/" + agentName + "_" + role + "_" + safeName + ".png";
                    ExportTextureToPng(t2d, texPath, isSrgb);
                    AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
                    ConfigureExtractedTexture(texPath, isNormal, isSrgb);
                    exportedTex[t2d] = texPath;
                }

                Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (imported != null) copy.SetTexture(prop, imported);
            }

            string matPath = agentOut + "/" + copy.name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(copy, matPath);
            matCache[src] = copy;
            res[i] = copy;
        }
        return res;
    }

    static void ExportTextureToPng(Texture2D src, string outPath, bool srgb)
    {
        RenderTextureReadWrite rw = srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
        RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, rw);
        RenderTexture prev = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        Texture2D readable = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, !srgb);
        readable.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        readable.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(outPath, readable.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(readable);
    }

    static void ConfigureExtractedTexture(string texPath, bool isNormal, bool isSrgb)
    {
        TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (ti == null) return;
        ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = isSrgb;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 4;
        ti.isReadable = false;
        ti.maxTextureSize = isSrgb ? 1024 : 512;
        ti.textureCompression = TextureImporterCompression.Compressed;

        TextureImporterPlatformSettings web = ti.GetPlatformTextureSettings("WebGL");
        web.overridden = true;
        web.maxTextureSize = isSrgb ? 1024 : 512;
        web.format = TextureImporterFormat.Automatic;
        web.crunchedCompression = true;
        web.compressionQuality = 75;
        ti.SetPlatformTextureSettings(web);
        ti.SaveAndReimport();
    }

    static void MoveIfNeeded(string src, string dst)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(dst) != null) return;
        string err = AssetDatabase.MoveAsset(src, dst);
        if (!string.IsNullOrEmpty(err)) Debug.LogWarning($"MoveAsset {src} -> {dst}: {err}");
    }

    static void EnsureDir(string assetDir)
    {
        string[] parts = assetDir.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
