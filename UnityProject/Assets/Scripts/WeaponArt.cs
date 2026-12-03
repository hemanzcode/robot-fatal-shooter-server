using UnityEngine;

// Modelos das armas, granada, foguete e cartuchos (Resources/Weapons/Weapons.fbx) com materiais PBR.
public static class WeaponArt
{
    // Ordem igual a Weapons.All: VETOR (fuzil), PULSO (escopeta), SNIPER (ferrolho), BAZUCA, PLASMA.
    public static readonly string[] Names = { "Rifle", "Shotgun", "Rail", "Launcher", "Plasma" };
    public static readonly Vector3[] Muzzle = { new Vector3(0f, 0.035f, 0.57f), new Vector3(0f, 0.042f, 0.77f), new Vector3(0f, 0.045f, 1.06f), new Vector3(0f, 0.02f, 1.02f), new Vector3(0f, 0.02f, 0.28f) };
    // Onde a mao de apoio segura (para os agentes em terceira pessoa).
    public static readonly Vector3[] Support = { new Vector3(0f, 0.00f, 0.25f), new Vector3(0f, 0.00f, 0.34f), new Vector3(0f, -0.02f, 0.24f), new Vector3(0f, -0.1f, 0.42f), new Vector3(0f, -0.02f, 0.12f) };
    public static readonly Vector3[] Eject = { new Vector3(0.025f, 0.035f, 0.08f), new Vector3(0.026f, 0.03f, 0.08f), Vector3.zero, Vector3.zero, Vector3.zero };
    public static readonly Vector3 SprintPosOffset = new Vector3(-0.04f, -0.085f, -0.03f);
    public static readonly Vector3 SprintRotOffset = new Vector3(14f, -22f, 8f);
    public static readonly Vector3 HighReadyPosOffset = new Vector3(-0.07f, 0.06f, -0.18f);
    public static readonly Vector3 HighReadyRotOffset = new Vector3(-52f, 18f, -12f);

    static readonly System.Collections.Generic.Dictionary<string, Material> atlasCache = new System.Collections.Generic.Dictionary<string, Material>();
    static Shader skinShader;

    static Material AtlasFor(string modelName)
    {
        if (string.IsNullOrEmpty(modelName)) return null;
        Material m;
        if (atlasCache.TryGetValue(modelName, out m) && m != null) return m;
        Texture2D a = Resources.Load<Texture2D>("Weapons/Tex/" + modelName + "_a");
        if (a == null) return null;
        if (skinShader == null) skinShader = Resources.Load<Shader>("SkinSurface");
        if (skinShader == null) skinShader = Shader.Find("NeonArena/SkinSurface");
        if (skinShader == null) return null;
        m = new Material(skinShader);
        m.SetTexture("_BaseMap", a);
        Texture2D n = Resources.Load<Texture2D>("Weapons/Tex/" + modelName + "_n");
        Texture2D mk = Resources.Load<Texture2D>("Weapons/Tex/" + modelName + "_m");
        if (n != null) m.SetTexture("_NormalMap", n);
        if (mk != null) m.SetTexture("_MaskMap", mk);
        m.SetColor("_Color", Color.white);
        m.SetColor("_TeamColor", Color.clear);
        m.SetFloat("_UseMaps", 1f);
        atlasCache[modelName] = m;
        return m;
    }

    static Material For(string slot, Color glow)
    {
        string n = slot.ToLowerInvariant();
        if (n.StartsWith("metal")) return Art.PbrLocal("Metal046B", new Color(0.62f, 0.64f, 0.68f), 0.35f, 1.05f, 0f, 0.8f);
        if (n.StartsWith("poly")) return Art.PbrLocal("Plastic006", new Color(1.6f, 1.6f, 1.7f), 0.25f, 0.75f, 0f, 0.6f);
        if (n.StartsWith("dark")) return Art.PbrLocal("Plastic006", new Color(0.7f, 0.7f, 0.75f), 0.25f, 0.6f, 0f, 0.5f);
        if (n.StartsWith("wood")) return Art.PbrLocal("Planks037A", new Color(1.5f, 1.15f, 0.85f), 0.45f, 1.1f, 0f, 0.6f);
        if (n.StartsWith("brass")) return Art.PbrLocal("Metal032", new Color(1.5f, 1.05f, 0.4f), 0.2f, 1f, 0.4f, 0.3f);
        if (n.StartsWith("olive")) return Art.PbrLocal("Metal046B", new Color(0.75f, 0.95f, 0.5f), 0.2f, 0.6f, 0f, 0.8f);
        if (n.StartsWith("shell")) return Art.Mat(new Color(0.55f, 0.06f, 0.05f), Color.black, 0f, default(Color), 0.5f, 0f);
        // Vidro da mira: quase transparente (antes era opaco e tampava a visao ao mirar).
        if (n.StartsWith("lens")) return Art.Unlit(new Color(0.55f, 0.85f, 1f, 0.07f));
        if (n.StartsWith("glow")) return Art.Glow(glow.maxColorComponent < 0.05f ? Art.Orange : glow, 1.5f);
        if (n.StartsWith("paint")) return Art.PbrLocal("Metal046B", glow * 1.6f, 0.8f, 0.8f, 0f, 0.5f);
        if (n.StartsWith("hide")) return Art.PbrLocal("Ground054", glow, 0.9f, 0.7f, 0f, 1.4f);
        if (n.StartsWith("glass")) return Art.Mat(new Color(0.03f, 0.06f, 0.09f), Color.black, 0f, default(Color), 0.96f, 0.3f);
        if (n.StartsWith("rubber")) return Art.Mat(new Color(0.02f, 0.02f, 0.02f), Color.black, 0f, default(Color), 0.25f, 0f);
        if (n.StartsWith("bone")) return Art.Mat(new Color(0.85f, 0.82f, 0.7f), Color.black, 0f, default(Color), 0.5f, 0f);
        if (n.StartsWith("eye")) return Art.Glow(Art.Yellow, 1.2f);
        return Art.Mat(new Color(0.1f, 0.1f, 0.11f), Color.black, 0f, default(Color), 0.6f, 0.5f);
    }

    public static GameObject Part(string name, Transform parent, Color glow) { return Part(name, parent, glow, null, 0); }

    // skin (opcional): troca os materiais das pecas pintaveis; vidro da mira e luz do time ficam originais.
    public static GameObject Part(string name, Transform parent, Color glow, SkinDef skin, int weapon)
    {
        GameObject src = Resources.Load<GameObject>("Weapons/" + name);
        if (src == null)
        {
            // Sem o modelo (ainda nao importado): uma peca simples no lugar, para o jogo continuar testavel.
            return Art.Box(parent, Vector3.zero, new Vector3(0.05f, 0.08f, 0.5f), Art.Mat(new Color(0.1f, 0.1f, 0.12f), Color.black), false, name);
        }
        GameObject g = Object.Instantiate(src, parent);
        g.name = name;
        g.transform.localPosition = Vector3.zero;
        g.transform.localRotation = Quaternion.identity;
        g.transform.localScale = Vector3.one;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            Material[] ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                string slot = ms[i] != null ? ms[i].name : "";
                string sl = slot.ToLowerInvariant();
                if (sl.StartsWith("lens") || sl.StartsWith("glow"))
                    ms[i] = For(slot, glow);
                else
                    ms[i] = Skins.MaterialFor(skin, weapon, slot) ?? AtlasFor(name) ?? For(slot, glow);
            }
            r.sharedMaterials = ms;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        foreach (Collider c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        if (skin != null && skin.tipo == "textura" && Skins.Projected(weapon)) SetTileSize(g);
        return g;
    }

    // Estampa projetada (Skins.Projected): tamanho em metros proporcional ao comprimento desta arma.
    static void SetTileSize(GameObject g)
    {
        Bounds b = new Bounds();
        bool any = false;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null) mesh = mf.sharedMesh;
            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            if (smr != null) mesh = smr.sharedMesh;
            if (mesh == null) continue;
            Bounds mb = mesh.bounds;
            for (int k = 0; k < 8; k++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                Vector3 p = g.transform.InverseTransformPoint(r.transform.TransformPoint(c));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        if (!any) return;
        float len = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * Mathf.Abs(g.transform.lossyScale.x);
        float u = Mathf.Max(0.01f, len * Skins.TileFrac);
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
        {
            r.GetPropertyBlock(mpb);
            mpb.SetVector("_TriSize", new Vector4(u, u * Skins.TileAspect, 0f, 0f));
            r.SetPropertyBlock(mpb);
        }
    }

    public static GameObject Weapon(int index, Transform parent) { return Weapon(index, parent, null); }

    public static WeaponSocketProfile LoadProfile(int index)
    {
        index = Mathf.Clamp(index, 0, Names.Length - 1);
        return Resources.Load<WeaponSocketProfile>("Weapons/Profiles/" + Names[index]);
    }

    // Arma com skin: prioriza prefab padronizado com sockets em Resources/Weapons/Prefabs/;
    // para skins UV usa o modelo UV_A/UV_P com fallback dos sockets do profile.
    public static GameObject Weapon(int index, Transform parent, SkinDef skin)
    {
        index = Mathf.Clamp(index, 0, Names.Length - 1);
        string path = Skins.ModelPath(index, skin);
        if (path == Names[index])
        {
            GameObject prefab = Resources.Load<GameObject>("Weapons/Prefabs/" + Names[index]);
            if (prefab != null)
            {
                GameObject g = Object.Instantiate(prefab, parent);
                g.name = Names[index];
                g.transform.localPosition = Vector3.zero;
                g.transform.localRotation = Quaternion.identity;
                g.transform.localScale = Vector3.one;
                ApplySkinMaterials(g, Names[index], Weapons.All[index].color, skin, index);
                if (skin != null && skin.tipo == "textura" && Skins.Projected(index)) SetTileSize(g);
                return g;
            }
        }
        if (path != Names[index] && Resources.Load<GameObject>("Weapons/" + path) == null) path = Names[index];   // sem o modelo UV: original
        GameObject fallback = Part(path, parent, Weapons.All[index].color, skin, index);
        fallback.name = Names[index];
        return fallback;
    }

    static void ApplySkinMaterials(GameObject g, string modelName, Color glow, SkinDef skin, int weapon)
    {
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
        {
            Material[] ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                string slot = ms[i] != null ? ms[i].name : "";
                string sl = slot.ToLowerInvariant();
                if (sl.StartsWith("lens") || sl.StartsWith("glow"))
                    ms[i] = For(slot, glow);
                else
                    ms[i] = Skins.MaterialFor(skin, weapon, slot) ?? AtlasFor(modelName) ?? For(slot, glow);
            }
            r.sharedMaterials = ms;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
    }

    // Capsula deflagrada saindo da janela de ejecao.
    public static void Casing(int weapon, Vector3 pos, Quaternion rot, Vector3 inherit)
    {
        if (weapon > 1) return;
        GameObject holder = new GameObject("casing");
        holder.transform.SetPositionAndRotation(pos, rot);
        Part(weapon == 1 ? "Shell" : "Casing", holder.transform, Color.black);
        Rigidbody rb = holder.AddComponent<Rigidbody>();
        rb.mass = 0.02f;
        rb.linearVelocity = inherit + rot * new Vector3(Random.Range(1.6f, 2.4f), Random.Range(1.2f, 2f), Random.Range(-0.4f, 0.2f));
        rb.angularVelocity = Random.insideUnitSphere * 30f;
        SphereCollider sc = holder.AddComponent<SphereCollider>();
        sc.radius = 0.01f;
        holder.layer = 2;   // Ignore Raycast: nao atrapalha tiros
        Object.Destroy(holder, 2.5f);
    }
}
