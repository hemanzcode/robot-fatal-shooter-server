using UnityEditor;
using UnityEngine;

// Regras de importacao: mapas de normal/mascara em espaco linear, texturas de cenario com mipmaps e anisotropia.
public class AssetImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        TextureImporter ti = (TextureImporter)assetImporter;
        string p = assetPath.Replace('\\', '/');
        // Navegador/celular: memoria curta, texturas otimizadas para WebGL.
        TextureImporterPlatformSettings web = ti.GetPlatformTextureSettings("WebGL");
        web.overridden = true;
        web.format = TextureImporterFormat.Automatic;
        web.crunchedCompression = true;
        web.compressionQuality = 75;

        if (p.Contains("/Agents/GLB_Optimized/"))
        {
            string nl = System.IO.Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            bool isNorm = nl.Contains("_normal_");
            bool isAlbedo = nl.Contains("_albedo_");
            ti.textureType = isNorm ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = isAlbedo;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.isReadable = false;
            ti.maxTextureSize = isAlbedo ? 1024 : 512;
            ti.textureCompression = TextureImporterCompression.Compressed;
            web.maxTextureSize = isAlbedo ? 1024 : 512;
            ti.SetPlatformTextureSettings(web);
            return;
        }

        web.maxTextureSize = p.Contains("/Resources/Agents/") ? 512 : 1024;
        ti.SetPlatformTextureSettings(web);
        if (p.Contains("/Resources/Tex/"))
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(p);
            bool data = n.EndsWith("_n") || n.EndsWith("_m");
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !data;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;

            web.maxTextureSize = data ? 512 : 1024;
            ti.SetPlatformTextureSettings(web);
        }
        else if (p.Contains("/Resources/Agents/"))
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            ti.textureType = n.Contains("normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 2048;
            if (p.EndsWith(".png")) ti.alphaIsTransparency = true;
        }
        else if (p.Contains("/Resources/Weapons/") || p.Contains("/Resources/Hands/"))
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            bool isNorm = n.EndsWith("_n");
            bool isMask = n.EndsWith("_m");
            // SkinSurface.shader decodifica _NormalMap em RGB linear (OpenGL +Y), igual a Skins.cs (RGBA32).
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !(isNorm || isMask);
            ti.isReadable = false;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.filterMode = FilterMode.Trilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;

            web.maxTextureSize = (isNorm || isMask) ? 512 : 1024;
            web.compressionQuality = 80;
            ti.SetPlatformTextureSettings(web);

            TextureImporterPlatformSettings mob = ti.GetPlatformTextureSettings("Android");
            mob.overridden = true;
            mob.maxTextureSize = 1024;
            mob.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(mob);

            TextureImporterPlatformSettings ios = ti.GetPlatformTextureSettings("iPhone");
            ios.overridden = true;
            ios.maxTextureSize = 1024;
            ios.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(ios);
        }
        else if (p.Contains("/Resources/Sky/"))
        {
            ti.textureType = TextureImporterType.Default;
            ti.textureShape = TextureImporterShape.Texture2D;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }

    // Sons gravados (mobile-first): Mono, DecompressOnLoad; ADPCM para tiros/impactos curtos e Vorbis 75% para caudas longas.
    void OnPreprocessAudio()
    {
        string p = assetPath.Replace('\\', '/');
        if (!p.Contains("/Resources/Sfx/")) return;
        AudioImporter ai = (AudioImporter)assetImporter;
        ai.forceToMono = true;
        string name = System.IO.Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
        bool longTail = name.StartsWith("explosion") || name.StartsWith("sniper") || name.Contains("_far");
        AudioImporterSampleSettings st = ai.defaultSampleSettings;
        st.loadType = AudioClipLoadType.DecompressOnLoad;
        if (longTail)
        {
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = 0.75f;
        }
        else
        {
            st.compressionFormat = AudioCompressionFormat.ADPCM;
        }
        ai.defaultSampleSettings = st;

        // WebGL: Vorbis 75% reduz tamanho sem perda audivel; SFX curtos em DecompressOnLoad.
        AudioImporterSampleSettings webSt = st;
        webSt.compressionFormat = AudioCompressionFormat.Vorbis;
        webSt.quality = 0.75f;
        webSt.loadType = AudioClipLoadType.DecompressOnLoad;
        ai.SetOverrideSampleSettings("WebGL", webSt);
    }

    static bool IsAgent(string path) { return path.Replace('\\', '/').Contains("/Resources/Agents/"); }
    // Pacote "Rifle 8-Way Locomotion" do Mixamo (um FBX por animacao).
    static bool IsAnims8(string path) { return path.Replace('\\', '/').Contains("/Resources/Agents/Anims8/"); }
    static bool IsViewAsset(string path)
    {
        string p = path.Replace('\\', '/');
        return p.Contains("/Resources/Weapons/") || p.Contains("/Resources/Hands/");
    }

    // Agentes: esqueleto humanoide (para compartilhar as animacoes de captura de movimento).
    void OnPreprocessModel()
    {
        ModelImporter mi = (ModelImporter)assetImporter;
        if (IsAgent(assetPath))
        {
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = assetPath.EndsWith("Anims.fbx") || IsAnims8(assetPath);
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
        }
        else if (IsViewAsset(assetPath))
        {
            string p = assetPath.Replace('\\', '/');
            bool isRiggedHands = p.EndsWith("ArmsRigged.fbx", System.StringComparison.OrdinalIgnoreCase);
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            if (isRiggedHands)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.optimizeBones = false;
                mi.skinWeights = ModelImporterSkinWeights.Standard;
                mi.maxBonesPerVertex = 4;
            }
        }
    }

    void OnPreprocessAnimation()
    {
        if (IsAnims8(assetPath)) { PreprocessAnims8(); return; }
        if (!IsAgent(assetPath) || !assetPath.EndsWith("Anims.fbx")) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.loopTime = true;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;
            c.lockRootHeightY = true; c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
    }

    // Mixamo: o take vem com o nome "mixamo.com"; o clipe recebe o nome do arquivo ("run forward left").
    // Locomocao em loop e no lugar (o deslocamento fica no quadril, o jogo move o personagem);
    // mortes e pulo sem loop.
    void PreprocessAnims8()
    {
        ModelImporter mi = (ModelImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool loop = name.StartsWith("idle") || name.StartsWith("walk") || name.StartsWith("run") || name.StartsWith("sprint") || name == "jump loop";
        ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.name = name;
            c.loopTime = loop;
            c.loopPose = false;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;
            c.lockRootHeightY = true; c.keepOriginalPositionY = true;
            // XZ fica como root motion (descartado: applyRootMotion = false), assim o quadril fica
            // sempre no centro da capsula/hitbox em vez de andar ate 1 m para frente durante o passo.
            c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = false;
        }
        mi.clipAnimations = clips;
    }

    // Cabelo, sobrancelhas e cilios usam recorte por alfa; o resto e opaco.
    void OnPostprocessModel(GameObject go)
    {
        if (!IsAgent(assetPath)) return;
        string[] cutNames = { "short", "bob", "ponytail", "braid", "afro", "eyebrow", "eyelash" };
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name.ToLowerInvariant();
            bool cut = false;
            foreach (string k in cutNames) if (n.Contains(k)) cut = true;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_AlphaClip", cut ? 1f : 0f);
                m.SetFloat("_Cutoff", 0.3f);
                m.SetFloat("_SrcBlend", 1f);
                m.SetFloat("_DstBlend", 0f);
                m.SetFloat("_ZWrite", 1f);
                m.SetFloat("_Cull", cut ? 0f : 2f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (cut) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
                m.SetOverrideTag("RenderType", cut ? "TransparentCutout" : "Opaque");
                m.renderQueue = cut ? 2450 : 2000;
            }
        }
    }
}
