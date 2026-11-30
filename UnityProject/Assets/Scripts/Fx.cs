using System.Collections.Generic;
using UnityEngine;

// Efeitos visuais curtos: tracantes, faiscas, clarões e explosoes.
public class Fx : MonoBehaviour
{
    public float life = 0.2f;
    public Vector3 startScale = Vector3.one;
    public Vector3 endScale = Vector3.one;
    public Light lamp;
    float age;
    float lamp0;

    void Start()
    {
        if (lamp != null) lamp0 = lamp.intensity;
        transform.localScale = startScale;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / life);
        transform.localScale = Vector3.Lerp(startScale, endScale, k);
        if (lamp != null) lamp.intensity = lamp0 * (1f - k);
        if (k >= 1f) Destroy(gameObject);
    }

    static Fx Blob(Vector3 pos, Color c, float s0, float s1, float life, Transform parent = null)
    {
        GameObject g = Art.Prim(PrimitiveType.Sphere, null, pos, Vector3.one * s0, Art.Glow(c, 2.2f), false, "fx");
        if (parent != null) g.transform.SetParent(parent, true);
        Fx f = g.AddComponent<Fx>();
        f.life = life;
        f.startScale = Vector3.one * s0;
        f.endScale = Vector3.one * s1;
        return f;
    }

    public static void Tracer(Vector3 a, Vector3 b, Color c, float width = 0.025f, float life = 0.08f, Transform muzzleRef = null)
    {
        BulletTracer(a, b, c, width, life, muzzleRef);
    }

    public static void BulletTracer(Vector3 start, Vector3 end, Color c, float width, float life, Transform muzzleRef = null)
    {
        Vector3 delta = end - start;
        float dist = delta.magnitude;
        if (dist < 0.02f) return;
        EnsureBallisticPool();

        int idx = tracerCursor;
        tracerCursor = (tracerCursor + 1) % TracerPoolSize;
        ref TracerSlot s = ref tracerPool[idx];
        s.start = start;
        s.end = end;
        s.muzzleRef = muzzleRef;
        s.width = Mathf.Max(0.006f, width);
        s.color = c;
        s.age = 0f;
        s.life = Mathf.Max(0.03f, life);
        s.active = true;

        s.lr.startWidth = s.width;
        s.lr.endWidth = s.width;
        s.lr.SetPosition(0, start);
        s.lr.SetPosition(1, Vector3.Lerp(start, end, Mathf.Min(1f, 6f / dist)));
        s.lr.startColor = new Color(c.r, c.g, c.b, c.a * 0.35f);
        s.lr.endColor = c;
        s.root.SetActive(true);
    }

    public static int BeginSniperTrail(Vector3 start)
    {
        EnsureBallisticPool();
        int idx = sniperTrailCursor;
        sniperTrailCursor = (sniperTrailCursor + 1) % SniperTrailPoolSize;
        ref SniperTrailSlot s = ref sniperTrailPool[idx];
        s.count = 1;
        s.points[0] = start;
        s.finished = false;
        s.age = 0f;
        s.life = 0.55f;
        s.active = true;
        s.lr.positionCount = 1;
        s.lr.SetPosition(0, start);
        Color head = new Color(0.96f, 0.95f, 0.92f, 0.48f);
        Color tail = new Color(0.88f, 0.90f, 0.94f, 0.04f);
        s.lr.startColor = tail;
        s.lr.endColor = head;
        s.root.SetActive(true);
        return idx;
    }

    public static void StepSniperTrail(int id, Vector3 pos)
    {
        if (sniperTrailPool == null || id < 0 || id >= SniperTrailPoolSize) return;
        ref SniperTrailSlot s = ref sniperTrailPool[id];
        if (!s.active || s.finished) return;
        if (s.count < SniperTrailMaxPts)
        {
            s.points[s.count] = pos;
            s.count++;
            s.lr.positionCount = s.count;
            s.lr.SetPosition(s.count - 1, pos);
        }
        else
        {
            s.points[SniperTrailMaxPts - 1] = pos;
            s.lr.SetPosition(SniperTrailMaxPts - 1, pos);
        }
    }

    public static void EndSniperTrail(int id, Vector3 hitPos)
    {
        if (sniperTrailPool == null || id < 0 || id >= SniperTrailPoolSize) return;
        ref SniperTrailSlot s = ref sniperTrailPool[id];
        if (!s.active) return;
        StepSniperTrail(id, hitPos);
        s.finished = true;
        s.age = 0f;
    }

    public static void SniperVapor(Vector3 from, Vector3 to)
    {
        if (Scale < 0.25f) return;
        EnsureBallisticPool();
        int count = Scale < 0.6f ? 1 : 2;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Vector3 p = Vector3.Lerp(from, to, t) + Random.insideUnitSphere * 0.02f;
            EmitDust(p, Vector3.up * 0.18f + Random.insideUnitSphere * 0.08f, 0.055f, 0.28f, new Color(0.90f, 0.92f, 0.95f, 0.14f));
        }
    }

    public static void ImpactConcrete(Vector3 point, Vector3 normal)
    {
        EnsureBallisticPool();
        Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        int dustCount = Mathf.Clamp(Mathf.RoundToInt(3.5f * Scale), 1, 4);
        for (int i = 0; i < dustCount; i++)
        {
            Vector3 vel = n * Random.Range(0.7f, 1.8f) + Random.insideUnitSphere * 0.65f;
            EmitDust(point + n * 0.02f, vel, Random.Range(0.11f, 0.20f), Random.Range(0.28f, 0.45f), new Color(0.68f, 0.65f, 0.60f, Random.Range(0.28f, 0.42f)));
        }
        int chipCount = Mathf.Clamp(Mathf.RoundToInt(2.5f * Scale), 1, 3);
        for (int i = 0; i < chipCount; i++)
        {
            Vector3 vel = n * Random.Range(1.8f, 3.6f) + Random.insideUnitSphere * 1.3f;
            EmitDust(point + n * 0.015f, vel, Random.Range(0.025f, 0.045f), Random.Range(0.18f, 0.30f), new Color(0.24f, 0.23f, 0.22f, 0.85f));
        }
        EmitDecal(point, n, holeSprite, new Color(0.12f, 0.12f, 0.12f, 0.85f), Random.Range(0.09f, 0.13f), 16f);
    }

    public static void ImpactWood(Vector3 point, Vector3 normal, Color woodTint)
    {
        EnsureBallisticPool();
        Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        Color dustCol = Color.Lerp(new Color(0.66f, 0.52f, 0.36f, 1f), woodTint, 0.45f);
        dustCol.a = 0.38f;
        int dustCount = Mathf.Clamp(Mathf.RoundToInt(3f * Scale), 1, 3);
        for (int i = 0; i < dustCount; i++)
        {
            Vector3 vel = n * Random.Range(0.6f, 1.5f) + Random.insideUnitSphere * 0.6f;
            EmitDust(point + n * 0.02f, vel, Random.Range(0.10f, 0.18f), Random.Range(0.24f, 0.40f), dustCol);
        }
        int splinterCount = Mathf.Clamp(Mathf.RoundToInt(3f * Scale), 1, 3);
        Color splinterCol = new Color(dustCol.r * 0.8f, dustCol.g * 0.72f, dustCol.b * 0.62f, 0.9f);
        for (int i = 0; i < splinterCount; i++)
        {
            Vector3 vel = n * Random.Range(2.0f, 3.8f) + Random.insideUnitSphere * 1.4f;
            EmitDust(point + n * 0.015f, vel, Random.Range(0.028f, 0.05f), Random.Range(0.16f, 0.26f), splinterCol);
        }
        EmitDecal(point, n, holeSprite, new Color(0.22f, 0.14f, 0.08f, 0.88f), Random.Range(0.10f, 0.14f), 14f);
    }

    public static void ImpactMetal(Vector3 point, Vector3 normal, Vector3 inDir)
    {
        EnsureBallisticPool();
        Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        Vector3 refl = inDir.sqrMagnitude > 0.001f ? Vector3.Reflect(inDir.normalized, n) : n;
        int sparkCount = Mathf.Clamp(Mathf.RoundToInt(6f * Scale), 2, 7);
        for (int i = 0; i < sparkCount; i++)
        {
            Vector3 dir = Vector3.Lerp(refl, n, Random.Range(0.15f, 0.65f)) + Random.insideUnitSphere * 0.45f;
            Vector3 vel = dir.normalized * Random.Range(3.2f, 7.5f);
            Color sc = Color.Lerp(new Color(1f, 0.55f, 0.15f, 1f), new Color(1f, 0.92f, 0.55f, 1f), Random.value);
            EmitSpark(point + n * 0.015f, vel, Random.Range(0.022f, 0.042f), Random.Range(0.12f, 0.24f), sc);
        }
        EmitDust(point + n * 0.02f, n * Random.Range(0.5f, 1.1f), 0.10f, 0.28f, new Color(0.55f, 0.55f, 0.58f, 0.24f));
    }

    // Descarga eletrica entre a e b: raio em zigue-zague que treme, nucleo branco fino + brilho colorido, e some rapido.
    static Material arcMat;
    public static void Arc(Vector3 a, Vector3 b, Color c, float life = 0.16f)
    {
        if (arcMat == null)
        {
            // Textura de perfil macio na largura: centro forte, bordas somem (o raio nao fica "chapado").
            Texture2D t = new Texture2D(4, 32, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
            {
                float v = 1f - Mathf.Abs((y + 0.5f) / 32f * 2f - 1f);
                float al = Mathf.Pow(v, 1.8f);
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, al));
            }
            t.Apply();
            arcMat = new Material(Shader.Find("Sprites/Default"));
            arcMat.mainTexture = t;
        }
        GameObject g = new GameObject("arc");
        ArcFx f = g.AddComponent<ArcFx>();
        f.Init(a, b, c, life, arcMat, true);
        // Galhinho saindo do meio de vez em quando.
        if (Random.value < 0.45f)
        {
            Vector3 m = Vector3.Lerp(a, b, Random.Range(0.3f, 0.8f));
            Vector3 e = m + (Random.onUnitSphere * 0.6f + (b - a).normalized * 0.4f) * Random.Range(0.4f, 0.9f);
            GameObject g2 = new GameObject("arc");
            g2.AddComponent<ArcFx>().Init(m, e, c, life * 0.7f, arcMat, false);
        }
    }

    public static void Spark(Vector3 point, Vector3 normal, Color c)
    {
        EnsureBallisticPool();
        Vector3 n = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        int cnt = Mathf.Clamp(Mathf.RoundToInt(4f * Scale), 2, 5);
        for (int i = 0; i < cnt; i++)
        {
            Vector3 vel = (n + Random.insideUnitSphere * 0.7f).normalized * Random.Range(2.2f, 5.2f);
            EmitSpark(point + n * 0.02f, vel, Random.Range(0.022f, 0.038f), Random.Range(0.12f, 0.22f), c);
        }
    }

    public static void Flash(Transform muzzle, Color c)
    {
        Flash(muzzle, c, 1f, 1f);
    }

    public static void Flash(Transform muzzle, Color c, float scale, float smokeAmount)
    {
        if (muzzle == null) return;
        EnsureMuzzlePool();
        SpawnMuzzleFlash(muzzle, c, scale);
        SpawnMuzzleSmoke(muzzle, smokeAmount);
    }

    // ---------- Muzzle Flash (Cross-Quad + Billboard Aditivo) & Fumaca no Cano (Pooled, Mobile-First) ----------

    const int FlashPoolSize = 10;
    const int SmokePoolSize = 28;

    static Texture2D muzzleTex;
    static Material muzzleMat;
    static Material muzzleSmokeMat;
    static MuzzleFxHost muzzleHost;

    struct FlashSlot
    {
        public GameObject root;
        public Transform frontQuad;
        public Renderer[] renderers;
        public Transform follow;
        public float rollDeg;
        public float baseScale;
        public float age;
        public float life;
        public Color color;
        public bool active;
    }

    struct SmokeSlot
    {
        public GameObject root;
        public Renderer rend;
        public Vector3 pos;
        public Vector3 vel;
        public float rollDeg;
        public float rollSpeed;
        public float startSize;
        public float endSize;
        public float startAlpha;
        public float age;
        public float life;
        public bool active;
    }

    static FlashSlot[] flashPool;
    static SmokeSlot[] smokePool;
    static int flashCursor;
    static int smokeCursor;
    static Light pooledMuzzleLamp;
    static float pooledLampAge;
    static float pooledLampLife;
    static float pooledLampIntensity;
    static Transform residualMuzzle;
    static float residualUntil;
    static float nextResidualAt;
    static float lastMuzzleShotAt;
    static MaterialPropertyBlock muzzleMpb;
    static readonly int PropColor = Shader.PropertyToID("_Color");
    static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

    static void EnsureQuadMesh()
    {
        if (quadMesh != null) return;
        quadMesh = new Mesh();
        quadMesh.vertices = new Vector3[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quadMesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        quadMesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
        quadMesh.RecalculateNormals();
        quadMesh.RecalculateBounds();
    }

    static void MuzzleAssets()
    {
        BlastAssets();
        EnsureQuadMesh();
        if (muzzleMpb == null) muzzleMpb = new MaterialPropertyBlock();

        if (muzzleTex == null)
        {
            const int S = 64;
            muzzleTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            muzzleTex.wrapMode = TextureWrapMode.Clamp;
            muzzleTex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f;
                    float dy = (y + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    // Nucleo quente + 6 linguas de chama em estrela + micro-faiscas
                    float rays = 0.5f + 0.5f * Mathf.Cos(ang * 6f + Mathf.Sin(ang * 3f) * 0.6f);
                    float star = Mathf.Pow(rays, 2.2f);
                    float core = Mathf.Exp(-r * r * 11f);
                    float flare = Mathf.Clamp01(1f - r * (1.05f + (1f - star) * 0.85f));
                    flare = Mathf.Pow(flare, 1.7f) * (0.45f + 0.55f * star);

                    float n = Mathf.PerlinNoise(x * 0.28f + 3.1f, y * 0.28f + 7.4f);
                    float sparkMask = (r > 0.35f && r < 0.92f && n > 0.78f) ? (n - 0.78f) * 3.5f * (1f - r) : 0f;

                    float intensity = Mathf.Clamp01(core * 1.15f + flare * 0.85f + sparkMask);
                    float edgeFade = Mathf.Clamp01((1f - r) * 4f);
                    float alpha = intensity * edgeFade;

                    // Branco-amarelado no nucleo -> laranja-ambar nas pontas
                    Color col = Color.Lerp(new Color(1f, 0.48f, 0.12f, 1f), new Color(1f, 0.97f, 0.86f, 1f), Mathf.Clamp01(core * 1.25f));
                    px[y * S + x] = new Color(col.r, col.g, col.b, alpha);
                }
            }
            muzzleTex.SetPixels(px);
            muzzleTex.Apply();
        }

        if (muzzleMat == null)
        {
            Shader addSh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (addSh != null)
            {
                muzzleMat = new Material(addSh);
                muzzleMat.SetFloat("_Surface", 1f);
                muzzleMat.SetFloat("_Blend", 1f);
                muzzleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                muzzleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                muzzleMat.SetFloat("_ZWrite", 0f);
                muzzleMat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                muzzleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                muzzleMat.EnableKeyword("_BLENDMODE_ADD");
                muzzleMat.renderQueue = 3000;
            }
            else
            {
                Shader fb = Shader.Find("Particles/Standard Unlit");
                if (fb == null) fb = Shader.Find("Sprites/Default");
                muzzleMat = new Material(fb);
                muzzleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                muzzleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                muzzleMat.SetInt("_ZWrite", 0);
                muzzleMat.renderQueue = 3000;
            }
            muzzleMat.mainTexture = muzzleTex;
        }

        if (muzzleSmokeMat == null)
        {
            muzzleSmokeMat = new Material(Shader.Find("Sprites/Default"));
            muzzleSmokeMat.mainTexture = puffTex;
            muzzleSmokeMat.color = new Color(0.76f, 0.73f, 0.70f, 1f);
            muzzleSmokeMat.renderQueue = 3001;
        }
    }

    static MeshRenderer MakePoolQuad(Transform parent, string name, Material mat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
    {
        GameObject q = new GameObject(name);
        q.transform.SetParent(parent, false);
        q.transform.localPosition = localPos;
        q.transform.localEulerAngles = localEuler;
        q.transform.localScale = localScale;
        MeshFilter mf = q.AddComponent<MeshFilter>();
        mf.sharedMesh = quadMesh;
        MeshRenderer mr = q.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return mr;
    }

    static void EnsureMuzzlePool()
    {
        if (muzzleHost != null && flashPool != null && smokePool != null) return;
        MuzzleAssets();

        GameObject hostGo = new GameObject("MuzzleFxPool");
        muzzleHost = hostGo.AddComponent<MuzzleFxHost>();

        flashPool = new FlashSlot[FlashPoolSize];
        for (int i = 0; i < FlashPoolSize; i++)
        {
            GameObject root = new GameObject("mf_" + i);
            root.transform.SetParent(hostGo.transform, false);
            // 2 planos cruzados em X ao longo do cano (Z) + 1 billboard frontal
            MeshRenderer r1 = MakePoolQuad(root.transform, "q1", muzzleMat, new Vector3(0f, 0f, 0.13f), new Vector3(0f, 90f, 0f), new Vector3(0.32f, 0.22f, 1f));
            MeshRenderer r2 = MakePoolQuad(root.transform, "q2", muzzleMat, new Vector3(0f, 0f, 0.13f), new Vector3(90f, 90f, 0f), new Vector3(0.32f, 0.22f, 1f));
            MeshRenderer r3 = MakePoolQuad(root.transform, "front", muzzleMat, new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(0.24f, 0.24f, 1f));
            root.SetActive(false);
            flashPool[i] = new FlashSlot
            {
                root = root,
                frontQuad = r3.transform,
                renderers = new Renderer[] { r1, r2, r3 }
            };
        }

        smokePool = new SmokeSlot[SmokePoolSize];
        for (int i = 0; i < SmokePoolSize; i++)
        {
            GameObject root = new GameObject("ms_" + i);
            root.transform.SetParent(hostGo.transform, false);
            MeshRenderer mr = MakePoolQuad(root.transform, "q", muzzleSmokeMat, Vector3.zero, Vector3.zero, Vector3.one);
            root.SetActive(false);
            smokePool[i] = new SmokeSlot { root = root, rend = mr };
        }

        GameObject lampGo = new GameObject("mf_lamp");
        lampGo.transform.SetParent(hostGo.transform, false);
        pooledMuzzleLamp = lampGo.AddComponent<Light>();
        pooledMuzzleLamp.type = LightType.Point;
        pooledMuzzleLamp.range = 4.5f;
        pooledMuzzleLamp.shadows = LightShadows.None;
        pooledMuzzleLamp.enabled = false;

        flashCursor = 0;
        smokeCursor = 0;
        pooledLampAge = 999f;
        residualMuzzle = null;
        residualUntil = -1f;
    }

    static void SpawnMuzzleFlash(Transform muzzle, Color c, float scale)
    {
        int idx = flashCursor;
        flashCursor = (flashCursor + 1) % FlashPoolSize;
        ref FlashSlot s = ref flashPool[idx];
        s.follow = muzzle;
        s.rollDeg = Random.Range(0f, 360f);
        s.baseScale = Random.Range(0.85f, 1.20f) * Mathf.Max(0.25f, scale);
        s.age = 0f;
        s.life = Random.Range(0.036f, 0.052f);
        s.color = new Color(c.r * 1.4f, c.g * 1.4f, c.b * 1.4f, 1f);
        s.active = true;

        s.root.transform.position = muzzle.position;
        s.root.transform.rotation = muzzle.rotation * Quaternion.Euler(0f, 0f, s.rollDeg);
        s.root.transform.localScale = Vector3.one * s.baseScale;
        s.root.SetActive(true);
        ApplyMuzzleColor(s.renderers, s.color);

        // Mobile-First: zero PointLight por tiro no mobile; opcional apenas no preset NITIDO (gfx == 2)
        if (Settings.gfx >= 2 && pooledMuzzleLamp != null)
        {
            pooledMuzzleLamp.transform.position = muzzle.position;
            pooledMuzzleLamp.color = c;
            pooledLampIntensity = 2.6f * Mathf.Clamp(scale, 0.6f, 1.8f);
            pooledMuzzleLamp.intensity = pooledLampIntensity;
            pooledMuzzleLamp.enabled = true;
            pooledLampAge = 0f;
            pooledLampLife = 0.042f;
        }
    }

    static void SpawnMuzzleSmoke(Transform muzzle, float smokeAmount)
    {
        if (smokeAmount <= 0.05f) return;
        lastMuzzleShotAt = Time.time;
        if (Scale >= 0.35f && smokeAmount > 0.25f)
        {
            residualMuzzle = muzzle;
            residualUntil = Time.time + 0.95f * Mathf.Clamp(smokeAmount, 0.4f, 1.5f);
            nextResidualAt = Time.time + 0.14f;
        }

        int count = Mathf.Clamp(Mathf.RoundToInt(Random.Range(2f, 3.2f) * smokeAmount * Scale), 1, 4);
        Vector3 fwd = muzzle.forward;
        Vector3 right = muzzle.right;
        Vector3 up = muzzle.up;
        for (int i = 0; i < count; i++)
        {
            Vector3 vel = fwd * Random.Range(1.8f, 3.2f) + right * Random.Range(-0.45f, 0.45f) + up * Random.Range(0.15f, 0.65f);
            EmitSmokePuff(muzzle.position + fwd * Random.Range(0.02f, 0.08f), vel,
                          Random.Range(0.06f, 0.09f) * smokeAmount, Random.Range(0.20f, 0.30f) * smokeAmount,
                          Random.Range(0.18f, 0.28f), Random.Range(0.35f, 0.58f));
        }
    }

    static void EmitSmokePuff(Vector3 pos, Vector3 vel, float startSize, float endSize, float alpha, float life)
    {
        int idx = smokeCursor;
        smokeCursor = (smokeCursor + 1) % SmokePoolSize;
        ref SmokeSlot s = ref smokePool[idx];
        s.pos = pos;
        s.vel = vel;
        s.rollDeg = Random.Range(0f, 360f);
        s.rollSpeed = Random.Range(-45f, 45f);
        s.startSize = startSize;
        s.endSize = endSize;
        s.startAlpha = alpha;
        s.age = 0f;
        s.life = life;
        s.active = true;

        s.root.transform.position = pos;
        s.root.transform.localScale = Vector3.one * startSize;
        s.root.SetActive(true);
        ApplySmokeAlpha(s.rend, alpha);
    }

    static void ApplyMuzzleColor(Renderer[] rends, Color c)
    {
        muzzleMpb.SetColor(PropColor, c);
        muzzleMpb.SetColor(PropBaseColor, c);
        for (int i = 0; i < rends.Length; i++) rends[i].SetPropertyBlock(muzzleMpb);
    }

    static void ApplySmokeAlpha(Renderer rend, float a)
    {
        Color c = new Color(0.76f, 0.73f, 0.70f, a);
        muzzleMpb.SetColor(PropColor, c);
        muzzleMpb.SetColor(PropBaseColor, c);
        rend.SetPropertyBlock(muzzleMpb);
    }

    internal static void TickMuzzlePools(float dt)
    {
        Camera cam = (Game.I != null && Game.I.pc != null && Game.I.pc.cam != null) ? Game.I.pc.cam : Camera.main;
        Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;

        for (int i = 0; i < FlashPoolSize; i++)
        {
            ref FlashSlot s = ref flashPool[i];
            if (!s.active) continue;
            s.age += dt;
            float k = s.age / s.life;
            if (k >= 1f)
            {
                s.active = false;
                s.root.SetActive(false);
                continue;
            }
            if (s.follow != null)
            {
                s.root.transform.position = s.follow.position;
                s.root.transform.rotation = s.follow.rotation * Quaternion.Euler(0f, 0f, s.rollDeg);
            }
            if (s.frontQuad != null && cam != null)
                s.frontQuad.rotation = camRot * Quaternion.Euler(0f, 0f, s.rollDeg);

            float fade = 1f - k * k;
            float sc = s.baseScale * Mathf.Lerp(1f, 0.45f, k);
            s.root.transform.localScale = Vector3.one * sc;
            Color c = s.color;
            c.a = fade;
            ApplyMuzzleColor(s.renderers, c);
        }

        if (pooledMuzzleLamp != null && pooledMuzzleLamp.enabled)
        {
            pooledLampAge += dt;
            float lk = pooledLampAge / Mathf.Max(0.001f, pooledLampLife);
            if (lk >= 1f) pooledMuzzleLamp.enabled = false;
            else pooledMuzzleLamp.intensity = pooledLampIntensity * (1f - lk);
        }

        // Fio residual de fumaca pos-rajada
        if (residualMuzzle != null && Time.time < residualUntil)
        {
            if (Time.time > lastMuzzleShotAt + 0.08f && Time.time >= nextResidualAt)
            {
                nextResidualAt = Time.time + 0.18f;
                Vector3 v = residualMuzzle.forward * 0.35f + Vector3.up * 0.45f + new Vector3(Random.Range(-0.12f, 0.12f), 0f, Random.Range(-0.12f, 0.12f));
                EmitSmokePuff(residualMuzzle.position + residualMuzzle.forward * 0.03f, v, 0.045f, 0.18f, 0.14f, 0.68f);
            }
        }
        else residualMuzzle = null;

        float drag = Mathf.Exp(-5.5f * dt);
        for (int i = 0; i < SmokePoolSize; i++)
        {
            ref SmokeSlot s = ref smokePool[i];
            if (!s.active) continue;
            s.age += dt;
            float k = s.age / s.life;
            if (k >= 1f)
            {
                s.active = false;
                s.root.SetActive(false);
                continue;
            }
            s.vel *= drag;
            s.vel.y += 0.65f * dt;
            s.pos += s.vel * dt;
            s.rollDeg += s.rollSpeed * dt;
            s.root.transform.position = s.pos;
            s.root.transform.rotation = camRot * Quaternion.Euler(0f, 0f, s.rollDeg);
            s.root.transform.localScale = Vector3.one * Mathf.Lerp(s.startSize, s.endSize, k);
            float alpha = s.startAlpha * (1f - k) * (1f - k * 0.5f);
            ApplySmokeAlpha(s.rend, alpha);
        }
    }

    class MuzzleFxHost : MonoBehaviour
    {
        void Update() { TickMuzzlePools(Time.deltaTime); }
    }

    public static void Explosion(Vector3 pos, Color c, float radius)
    {
        Fx f = Blob(pos, c, 0.4f, radius * 1.6f, 0.28f);
        f.lamp = Art.PointLight(f.transform, Vector3.zero, c, radius * 4f, 5f);
        Blob(pos, Color.white, 0.2f, radius * 0.7f, 0.16f);
    }

    // ---------- Explosao de verdade: clarao, bola de fogo, fumaca, fagulhas e marca no chao ----------

    static Texture2D puffTex;
    static Material fireMat, smokeMat, sparkMat, scorchMat;

    static void BlastAssets()
    {
        if (puffTex != null) return;
        const int S = 64;
        puffTex = new Texture2D(S, S, TextureFormat.RGBA32, true);
        Color[] px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * 0.13f, y * 0.13f) * 0.5f + 0.5f;
                float a = Mathf.Clamp01(1f - d);
                px[y * S + x] = new Color(1f, 1f, 1f, a * a * n);
            }
        puffTex.SetPixels(px);
        puffTex.Apply();
        Shader sh = Shader.Find("Sprites/Default");
        fireMat = new Material(sh); fireMat.mainTexture = puffTex; fireMat.color = new Color(5f, 2.2f, 0.5f, 1f);
        smokeMat = new Material(sh); smokeMat.mainTexture = puffTex; smokeMat.color = new Color(0.16f, 0.14f, 0.13f, 0.9f);
        sparkMat = new Material(sh); sparkMat.mainTexture = puffTex; sparkMat.color = new Color(6f, 3.5f, 1f, 1f);
        scorchMat = new Material(sh); scorchMat.mainTexture = puffTex; scorchMat.color = new Color(0.02f, 0.02f, 0.02f, 0.85f);
    }

    public static float Scale = 1f;   // celular: menos particulas

    static ParticleSystem Burst(Vector3 pos, Material m, int count, float lifeMin, float lifeMax, float speedMin, float speedMax, float sizeMin, float sizeMax, float gravity, float grow, float shapeRadius)
    {
        count = Mathf.Max(3, Mathf.RoundToInt(count * Scale));
        GameObject g = new GameObject("blastFx");
        g.transform.position = pos;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.duration = 1f;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) });
        ParticleSystem.ShapeModule shp = ps.shape;
        shp.shapeType = ParticleSystemShapeType.Sphere;
        shp.radius = shapeRadius;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(gr);
        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, grow));
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        Destroy(g, lifeMax + 1.5f);
        return ps;
    }

    public static void Blast(Vector3 pos, float radius)
    {
        BlastAssets();
        float r = Mathf.Max(1f, radius);
        Burst(pos, fireMat, 26, 0.25f, 0.55f, 1.5f, r * 2.2f, r * 0.35f, r * 0.75f, -0.1f, 1.8f, r * 0.12f);
        Burst(pos + Vector3.up * 0.3f, smokeMat, 22, 1.4f, 2.6f, 0.6f, r * 0.9f, r * 0.45f, r * 0.9f, -0.06f, 2.6f, r * 0.2f);
        Burst(pos, sparkMat, 36, 0.4f, 0.9f, r * 1.5f, r * 4.5f, 0.05f, 0.14f, 1.2f, 0.3f, 0.1f);
        Fx f = Blob(pos, new Color(1f, 0.85f, 0.55f), 0.3f, r * 1.1f, 0.1f);
        f.lamp = Art.PointLight(f.transform, Vector3.zero, new Color(1f, 0.6f, 0.25f), r * 5f, 9f);

        // Marca de queimado no chao (se houver chao por perto).
        RaycastHit hit;
        if (Physics.Raycast(pos + Vector3.up * 0.3f, Vector3.down, out hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "scorch";
            q.transform.position = hit.point + hit.normal * 0.02f;
            q.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.value * 360f);
            q.transform.localScale = Vector3.one * r * 1.1f;
            Renderer qr = q.GetComponent<Renderer>();
            qr.sharedMaterial = scorchMat;
            qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(q, 25f);
        }
    }

    // ---------- Sangue: jato no acerto, mancha na parede atras, gotas e poca no chao, respingo na tela ----------

    static Material bloodMat, mistMat;
    static Material[] splatMats;
    static Texture2D[] splatTex;
    static Mesh quadMesh;
    static readonly Queue<GameObject> decals = new Queue<GameObject>();
    static readonly RaycastHit[] rayBuf = new RaycastHit[12];
    static int bloodFrame, bloodCount;
    static float fleshAt;

    static void BloodAssets()
    {
        if (splatMats != null && splatMats[0] != null) return;
        BlastAssets();
        Shader sh = Shader.Find("Sprites/Default");
        bloodMat = new Material(sh); bloodMat.mainTexture = puffTex; bloodMat.color = new Color(0.5f, 0.01f, 0.01f, 1f);
        mistMat = new Material(sh); mistMat.mainTexture = puffTex; mistMat.color = new Color(0.42f, 0.02f, 0.02f, 0.55f);
        splatTex = new Texture2D[3];
        splatMats = new Material[3];
        for (int i = 0; i < 3; i++)
        {
            splatTex[i] = SplatTexture(31 + i * 17);
            splatMats[i] = new Material(sh);
            splatMats[i].mainTexture = splatTex[i];
            splatMats[i].color = new Color(0.36f, 0.008f, 0.008f, 0.93f);
        }
        quadMesh = new Mesh();
        quadMesh.vertices = new Vector3[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quadMesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        quadMesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
        quadMesh.RecalculateNormals();
        quadMesh.RecalculateBounds();
    }

    // Mancha de respingo desenhada por codigo: bolha central irregular + gotas e filetes em volta.
    static Texture2D SplatTexture(int seed)
    {
        const int S = 128;
        System.Random r = new System.Random(seed);
        float[] a = new float[S * S];
        float p1 = (float)r.NextDouble() * 6.28f, p2 = (float)r.NextDouble() * 6.28f, p3 = (float)r.NextDouble() * 6.28f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy), th = Mathf.Atan2(dy, dx);
                float rad = 0.3f * (1f + 0.28f * Mathf.Sin(3f * th + p1) + 0.2f * Mathf.Sin(5f * th + p2) + 0.13f * Mathf.Sin(9f * th + p3));
                a[y * S + x] = Mathf.Clamp01((rad - d) / 0.05f);
            }
        int drops = 16 + r.Next(8);
        for (int k = 0; k < drops; k++)
        {
            float th = (float)r.NextDouble() * 6.28f, dist = 0.3f + (float)r.NextDouble() * 0.6f;
            float rad = 0.018f + (float)r.NextDouble() * 0.05f;
            bool streak = r.NextDouble() < 0.45;
            int steps = streak ? 7 : 1;
            for (int q = 0; q < steps; q++)
            {
                float dd = dist - q * rad * 0.9f, rr = rad * (1f - q / (float)(steps + 1));
                if (dd < 0.2f) break;
                float cx = Mathf.Cos(th) * dd, cy = Mathf.Sin(th) * dd;
                int x0 = Mathf.Max(0, (int)((cx - rr + 1f) * 0.5f * S) - 1), x1 = Mathf.Min(S - 1, (int)((cx + rr + 1f) * 0.5f * S) + 1);
                int y0 = Mathf.Max(0, (int)((cy - rr + 1f) * 0.5f * S) - 1), y1 = Mathf.Min(S - 1, (int)((cy + rr + 1f) * 0.5f * S) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = (x + 0.5f) / S * 2f - 1f - cx, dy = (y + 0.5f) / S * 2f - 1f - cy;
                        float v = Mathf.Clamp01((rr - Mathf.Sqrt(dx * dx + dy * dy)) / 0.02f);
                        if (v > a[y * S + x]) a[y * S + x] = v;
                    }
            }
        }
        Color[] px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float n = 0.65f + 0.35f * Mathf.PerlinNoise(x * 0.09f + seed, y * 0.09f);
                px[y * S + x] = new Color(n, n, n, a[y * S + x]);
            }
        Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    const int TracerPoolSize = 32;
    const int SniperTrailPoolSize = 8;
    const int SniperTrailMaxPts = 16;
    const int DecalPoolSize = 18;

    static Texture2D tracerTex, holeTex;
    static Sprite holeSprite;
    static Sprite[] bloodSplatSprites;
    static Material tracerAddMat, tracerLineMat, impactAlphaMat;
    static ParticleSystem impactDustPs, impactSparkPs, impactBloodPs;
    static BallisticFxHost ballisticHost;

    struct TracerSlot
    {
        public GameObject root;
        public LineRenderer lr;
        public Transform muzzleRef;
        public Vector3 start, end;
        public float width, age, life;
        public Color color;
        public bool active;
    }

    struct SniperTrailSlot
    {
        public GameObject root;
        public LineRenderer lr;
        public Vector3[] points;
        public int count;
        public float age, life;
        public bool finished, active;
    }

    struct DecalSlot
    {
        public GameObject root;
        public SpriteRenderer sr;
        public Color baseColor;
        public float age, life;
        public bool active;
    }

    static TracerSlot[] tracerPool;
    static SniperTrailSlot[] sniperTrailPool;
    static DecalSlot[] decalPool;
    static int tracerCursor, sniperTrailCursor, decalCursor;

    static Material CreateAdditiveMaterial(Texture2D tex)
    {
        Shader addSh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material m;
        if (addSh != null)
        {
            m = new Material(addSh);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.SetTexture("_BaseMap", tex);
            m.renderQueue = 3000;
        }
        else
        {
            Shader fb = Shader.Find("Particles/Standard Unlit");
            if (fb == null) fb = Shader.Find("Sprites/Default");
            m = new Material(fb);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000;
        }
        m.mainTexture = tex;
        return m;
    }

    static void BallisticAssets()
    {
        BloodAssets();
        if (tracerTex == null)
        {
            const int W = 64, H = 32;
            tracerTex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tracerTex.wrapMode = TextureWrapMode.Clamp;
            tracerTex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                float vy = Mathf.Abs((y + 0.5f) / H * 2f - 1f);
                float radial = Mathf.Pow(Mathf.Clamp01(1f - vy), 2.1f);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W; // 0 = cauda, 1 = ponta da bala
                    float head = Mathf.Clamp01((1f - u) / 0.14f);
                    float tail = Mathf.Pow(Mathf.Clamp01(u / 0.86f), 1.6f);
                    float along = u > 0.86f ? head : tail;
                    float a = radial * along;
                    Color c = Color.Lerp(new Color(1f, 0.72f, 0.30f, 1f), new Color(1f, 0.98f, 0.90f, 1f), Mathf.Clamp01((u - 0.55f) / 0.35f));
                    px[y * W + x] = new Color(c.r, c.g, c.b, a);
                }
            }
            tracerTex.SetPixels(px);
            tracerTex.Apply();
        }

        if (holeTex == null)
        {
            const int S = 64;
            holeTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            holeTex.wrapMode = TextureWrapMode.Clamp;
            holeTex.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(x * 0.22f + 1.7f, y * 0.22f + 5.3f);
                    float core = Mathf.Clamp01((0.34f + n * 0.12f - d) / 0.08f);
                    float rim = Mathf.Clamp01((0.68f + n * 0.18f - d) / 0.16f) * 0.42f;
                    float a = Mathf.Max(core, rim);
                    float shade = Mathf.Lerp(0.45f, 0.06f, core);
                    px[y * S + x] = new Color(shade, shade, shade, a);
                }
            holeTex.SetPixels(px);
            holeTex.Apply();
            holeSprite = Sprite.Create(holeTex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), S);
        }

        if (bloodSplatSprites == null && splatTex != null)
        {
            bloodSplatSprites = new Sprite[splatTex.Length];
            for (int i = 0; i < splatTex.Length; i++)
                bloodSplatSprites[i] = Sprite.Create(splatTex[i], new Rect(0f, 0f, splatTex[i].width, splatTex[i].height), new Vector2(0.5f, 0.5f), splatTex[i].width);
        }

        if (tracerAddMat == null) tracerAddMat = CreateAdditiveMaterial(tracerTex);
        if (tracerLineMat == null)
        {
            tracerLineMat = new Material(Shader.Find("Sprites/Default"));
            tracerLineMat.renderQueue = 3002;
        }
        if (impactAlphaMat == null)
        {
            impactAlphaMat = new Material(Shader.Find("Sprites/Default"));
            impactAlphaMat.mainTexture = puffTex;
            impactAlphaMat.renderQueue = 3001;
        }
    }

    static ParticleSystem CreateSharedPs(Transform parent, string name, Material mat, float gravity, int maxP, bool stretch, float velScale, float lenScale)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxP;
        var em = ps.emission;
        em.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.45f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(gr);
        var r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        if (stretch)
        {
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velScale;
            r.lengthScale = lenScale;
        }
        return ps;
    }

    static void EnsureBallisticPool()
    {
        if (ballisticHost != null && tracerPool != null && decalPool != null) return;
        BallisticAssets();

        GameObject hostGo = new GameObject("BallisticFxPool");
        ballisticHost = hostGo.AddComponent<BallisticFxHost>();

        impactDustPs = CreateSharedPs(hostGo.transform, "ps_dust", impactAlphaMat, 0.25f, 96, false, 0f, 1f);
        var dustSz = impactDustPs.sizeOverLifetime;
        dustSz.enabled = true;
        dustSz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.85f, 1f, 1.55f));

        impactSparkPs = CreateSharedPs(hostGo.transform, "ps_spark", tracerAddMat, 1.4f, 64, true, 0.035f, 1.8f);
        impactBloodPs = CreateSharedPs(hostGo.transform, "ps_blood", impactAlphaMat, 1.6f, 80, true, 0.04f, 1.4f);

        tracerPool = new TracerSlot[TracerPoolSize];
        for (int i = 0; i < TracerPoolSize; i++)
        {
            GameObject g = new GameObject("tr_" + i);
            g.transform.SetParent(hostGo.transform, false);
            LineRenderer lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = tracerLineMat;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.numCapVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            g.SetActive(false);
            tracerPool[i] = new TracerSlot { root = g, lr = lr };
        }

        sniperTrailPool = new SniperTrailSlot[SniperTrailPoolSize];
        AnimationCurve sniperCurve = new AnimationCurve(new Keyframe(0f, 0.008f), new Keyframe(0.75f, 0.016f), new Keyframe(1f, 0.022f));
        for (int i = 0; i < SniperTrailPoolSize; i++)
        {
            GameObject g = new GameObject("st_" + i);
            g.transform.SetParent(hostGo.transform, false);
            LineRenderer lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = tracerLineMat;
            lr.useWorldSpace = true;
            lr.widthCurve = sniperCurve;
            lr.widthMultiplier = 1f;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            g.SetActive(false);
            sniperTrailPool[i] = new SniperTrailSlot { root = g, lr = lr, points = new Vector3[SniperTrailMaxPts] };
        }

        decalPool = new DecalSlot[DecalPoolSize];
        for (int i = 0; i < DecalPoolSize; i++)
        {
            GameObject g = new GameObject("dc_" + i);
            g.transform.SetParent(hostGo.transform, false);
            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = impactAlphaMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            sr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            sr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            g.SetActive(false);
            decalPool[i] = new DecalSlot { root = g, sr = sr };
        }
        tracerCursor = 0;
        sniperTrailCursor = 0;
        decalCursor = 0;
    }

    static void EmitDust(Vector3 pos, Vector3 vel, float size, float life, Color col)
    {
        if (impactDustPs == null) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = vel,
            startSize = size,
            startLifetime = life,
            startColor = col,
            rotation = Random.Range(0f, 360f)
        };
        impactDustPs.Emit(ep, 1);
    }

    static void EmitSpark(Vector3 pos, Vector3 vel, float size, float life, Color col)
    {
        if (impactSparkPs == null) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = vel,
            startSize = size,
            startLifetime = life,
            startColor = col
        };
        impactSparkPs.Emit(ep, 1);
    }

    static void EmitBloodDrop(Vector3 pos, Vector3 vel, float size, float life, Color col)
    {
        if (impactBloodPs == null) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = vel,
            startSize = size,
            startLifetime = life,
            startColor = col
        };
        impactBloodPs.Emit(ep, 1);
    }

    static void EmitDecal(Vector3 p, Vector3 n, Sprite spr, Color col, float size, float life)
    {
        if (decalPool == null || spr == null) return;
        int idx = decalCursor;
        decalCursor = (decalCursor + 1) % DecalPoolSize;
        ref DecalSlot s = ref decalPool[idx];
        s.baseColor = col;
        s.age = 0f;
        s.life = life;
        s.active = true;
        s.sr.sprite = spr;
        s.sr.color = col;
        s.root.transform.position = p + n * 0.015f;
        s.root.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, Random.value * 360f);
        s.root.transform.localScale = Vector3.one * size;
        s.root.SetActive(true);
    }

    internal static void TickBallisticPools(float dt)
    {
        for (int i = 0; i < TracerPoolSize; i++)
        {
            ref TracerSlot s = ref tracerPool[i];
            if (!s.active) continue;
            s.age += dt;
            if (s.age >= s.life)
            {
                s.active = false;
                s.muzzleRef = null;
                s.root.SetActive(false);
                continue;
            }
            float k = Mathf.Clamp01(s.age / s.life);
            if (k < 0.25f && s.age < 0.025f && s.muzzleRef != null && s.muzzleRef.gameObject.activeInHierarchy)
                s.start = s.muzzleRef.position;

            float headT = Mathf.Clamp01(k / 0.45f);
            float tailT = Mathf.Clamp01((k - 0.12f) / 0.88f);
            float dist = Vector3.Distance(s.start, s.end);
            if (dist > 10f) tailT = Mathf.Max(tailT, headT - (10f / dist));

            s.lr.SetPosition(0, Vector3.Lerp(s.start, s.end, tailT));
            s.lr.SetPosition(1, Vector3.Lerp(s.start, s.end, headT));

            float fade = 1f - k * k;
            Color col = s.color;
            col.a *= fade;
            s.lr.startColor = new Color(col.r, col.g, col.b, col.a * 0.35f);
            s.lr.endColor = col;
        }

        if (sniperTrailPool != null)
        {
            for (int i = 0; i < SniperTrailPoolSize; i++)
            {
                ref SniperTrailSlot s = ref sniperTrailPool[i];
                if (!s.active || !s.finished) continue;
                s.age += dt;
                float k = s.age / s.life;
                if (k >= 1f)
                {
                    s.active = false;
                    s.root.SetActive(false);
                    continue;
                }
                float fade = (1f - k) * (1f - k * 0.4f);
                s.lr.startColor = new Color(0.88f, 0.90f, 0.94f, 0.04f * fade);
                s.lr.endColor = new Color(0.96f, 0.95f, 0.92f, 0.48f * fade);
            }
        }

        for (int i = 0; i < DecalPoolSize; i++)
        {
            ref DecalSlot s = ref decalPool[i];
            if (!s.active) continue;
            s.age += dt;
            float left = s.life - s.age;
            if (left <= 0f)
            {
                s.active = false;
                s.root.SetActive(false);
                continue;
            }
            if (left < 3f)
            {
                Color c = s.baseColor;
                c.a *= Mathf.Clamp01(left / 3f);
                s.sr.color = c;
            }
        }
    }

    class BallisticFxHost : MonoBehaviour
    {
        void Update() { TickBallisticPools(Time.deltaTime); }
    }

    public static void Warm() { BloodAssets(); MuzzleAssets(); BallisticAssets(); }

    // Primeira superficie do cenario no caminho (ignora atores e veiculos).
    static bool WorldRay(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
    {
        best = new RaycastHit();
        int n = Physics.RaycastNonAlloc(from, dir, rayBuf, dist, ~0, QueryTriggerInteraction.Ignore);
        float bd = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            Collider c = rayBuf[i].collider;
            if (c == null || rayBuf[i].distance >= bd) continue;
            if (c.GetComponentInParent<Actor>() != null || c.GetComponentInParent<Vehicle>() != null) continue;
            if (c is CharacterController) continue;
            bd = rayBuf[i].distance; best = rayBuf[i]; found = true;
        }
        return found;
    }

    static void Decal(Vector3 p, Vector3 n, float size, float life, float grow)
    {
        GameObject q = new GameObject("blood");
        q.AddComponent<MeshFilter>().sharedMesh = quadMesh;
        MeshRenderer r = q.AddComponent<MeshRenderer>();
        r.sharedMaterial = splatMats[Random.Range(0, splatMats.Length)];
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        q.transform.position = p + n * (0.012f + Random.value * 0.012f);
        q.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, Random.value * 360f);
        BloodDecal d = q.AddComponent<BloodDecal>();
        d.size = size; d.life = life; d.grow = grow;
        decals.Enqueue(q);
        int max = Scale < 1f ? 16 : 48;
        while (decals.Count > max) { GameObject old = decals.Dequeue(); if (old != null) Destroy(old); }
    }

    static void Spray(Vector3 pos, Vector3 dir, int count, float speedMin, float speedMax, float sizeMin, float sizeMax, float angle, float life)
    {
        count = Mathf.Max(2, Mathf.RoundToInt(count * Scale));
        GameObject g = new GameObject("bloodFx");
        g.transform.position = pos;
        g.transform.rotation = Quaternion.LookRotation(dir);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.duration = 1f;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.gravityModifier = 1.7f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) });
        ParticleSystem.ShapeModule shp = ps.shape;
        shp.shapeType = ParticleSystemShapeType.Cone;
        shp.angle = angle;
        shp.radius = 0.03f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(gr);
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = bloodMat;
        // Gotas esticadas na direcao do movimento.
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.045f;
        r.lengthScale = 1.4f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        Destroy(g, life + 0.6f);
    }

    // Acerto de bala/explosao em quem sangra (100% pooled). dir = para onde a bala ia.
    public static void Blood(Vector3 point, Vector3 dir, float dmg, bool head)
    {
        if (bloodFrame != Time.frameCount) { bloodFrame = Time.frameCount; bloodCount = 0; }
        if (++bloodCount > (Scale < 1f ? 3 : 7)) return;
        EnsureBallisticPool();
        if (dir.sqrMagnitude < 0.0001f) dir = Random.onUnitSphere;
        dir.Normalize();
        float k = Mathf.Clamp(dmg / 40f, 0.45f, 1.8f) * (head ? 1.35f : 1f);
        float rk = Mathf.Sqrt(k);
        Color dropCol = new Color(0.45f, 0.01f, 0.01f, 0.92f);

        int outCount = Mathf.Clamp(Mathf.RoundToInt(7f * k * Scale), 2, 10);
        for (int i = 0; i < outCount; i++)
        {
            Vector3 v = (dir + Vector3.up * 0.12f + Random.insideUnitSphere * 0.35f).normalized * Random.Range(2.0f, 5.5f * rk);
            EmitBloodDrop(point, v, Random.Range(0.03f, 0.075f), Random.Range(0.28f, 0.50f), dropCol);
        }
        int inCount = Mathf.Clamp(Mathf.RoundToInt(3f * k * Scale), 1, 4);
        for (int i = 0; i < inCount; i++)
        {
            Vector3 v = (-dir + Vector3.up * 0.3f + Random.insideUnitSphere * 0.55f).normalized * Random.Range(0.9f, 2.4f);
            EmitBloodDrop(point, v, Random.Range(0.025f, 0.06f), Random.Range(0.22f, 0.38f), dropCol);
        }
        EmitDust(point, dir * 0.4f + Vector3.up * 0.25f, 0.18f * rk, 0.30f, new Color(0.38f, 0.02f, 0.02f, 0.42f));
        if (Time.time - fleshAt > 0.07f)
        {
            fleshAt = Time.time;
            Sfx.At("flesh", point, 0.55f, head ? 1.25f : 1f);
            if (head) Sfx.At("headshot", point, 0.45f, Random.Range(0.96f, 1.04f));
        }

        if (bloodSplatSprites == null || bloodSplatSprites.Length == 0) return;
        RaycastHit h;
        Color splatCol = new Color(0.36f, 0.008f, 0.008f, 0.88f);
        if (WorldRay(point, dir, 3.0f, out h))
            EmitDecal(h.point, h.normal, bloodSplatSprites[Random.Range(0, bloodSplatSprites.Length)], splatCol, Random.Range(0.42f, 0.72f) * rk, 18f);
        if (Random.value < 0.50f * k)
        {
            Vector3 from = point + dir * Random.Range(0.15f, 0.85f) + new Vector3(Random.Range(-0.22f, 0.22f), 0f, Random.Range(-0.22f, 0.22f));
            if (WorldRay(from, Vector3.down, 3.2f, out h))
                EmitDecal(h.point, h.normal, bloodSplatSprites[Random.Range(0, bloodSplatSprites.Length)], splatCol, Random.Range(0.22f, 0.38f) * rk, 18f);
        }
    }

    // Morte: jorro maior e poca discreta embaixo do corpo (pooled).
    public static void BloodDeath(Vector3 chest, Vector3 feet)
    {
        EnsureBallisticPool();
        Color dropCol = new Color(0.45f, 0.01f, 0.01f, 0.92f);
        int cnt = Mathf.Clamp(Mathf.RoundToInt(14f * Scale), 4, 16);
        for (int i = 0; i < cnt; i++)
        {
            Vector3 v = (Vector3.up * 0.7f + Random.insideUnitSphere * 0.8f).normalized * Random.Range(1.5f, 4.5f);
            EmitBloodDrop(chest, v, Random.Range(0.035f, 0.085f), Random.Range(0.4f, 0.68f), dropCol);
        }
        EmitDust(chest, Vector3.up * 0.4f, 0.32f, 0.42f, new Color(0.38f, 0.02f, 0.02f, 0.45f));
        if (bloodSplatSprites != null && bloodSplatSprites.Length > 0)
        {
            RaycastHit h;
            if (WorldRay(feet + Vector3.up * 0.6f, Vector3.down, 3f, out h))
                EmitDecal(h.point, h.normal, bloodSplatSprites[Random.Range(0, bloodSplatSprites.Length)], new Color(0.34f, 0.008f, 0.008f, 0.90f), Random.Range(1.0f, 1.35f), 22f);
        }
    }

    // ---------- Dano levado: brilho vermelho nas bordas da tela (sem respingo) ----------

    static Texture2D vignetteTex, edgeTex, edgeVTex;
    static float hurt;                       // intensidade atual (0..1), sobe a cada dano e apaga sozinha
    static float hurtAt = -99f;
    static Vector3 hurtFrom; static bool hurtHasDir;

    static void HurtAssets()
    {
        if (vignetteTex != null) return;
        // Vinheta: transparente no meio, vermelho cheio nas bordas (curva suave, cantos mais fortes).
        const int S = 128;
        vignetteTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        vignetteTex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / S * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / S * 2f - 1f);
                float d = Mathf.Pow(Mathf.Pow(dx, 4f) + Mathf.Pow(dy, 4f), 0.25f);   // "quadrado arredondado", acompanha a tela
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.02f, d));
                px[y * S + x] = new Color(1f, 1f, 1f, a * a);
            }
        vignetteTex.SetPixels(px); vignetteTex.Apply();
        // Faixa lateral: forte na borda esquerda da textura, some para a direita.
        edgeTex = new Texture2D(64, 1, TextureFormat.RGBA32, false);
        edgeTex.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 64; x++) { float t = 1f - x / 63f; edgeTex.SetPixel(x, 0, new Color(1f, 1f, 1f, t * t * t)); }
        edgeTex.Apply();
        // Faixa de baixo (tiro pelas costas): forte embaixo, some para cima.
        edgeVTex = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        edgeVTex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 64; y++) { float t = 1f - y / 63f; edgeVTex.SetPixel(0, y, new Color(1f, 1f, 1f, t * t * t)); }
        edgeVTex.Apply();
    }

    public static void ScreenBlood(float dmg) { Hurt(dmg, false, Vector3.zero); }
    public static void ScreenBlood(float dmg, Vector3 from) { Hurt(dmg, true, from); }

    static void Hurt(float dmg, bool hasDir, Vector3 from)
    {
        float cur = CurrentHurt();
        hurt = Mathf.Clamp01(cur + Mathf.Lerp(0.35f, 0.9f, Mathf.Clamp01(dmg / 60f)));
        hurtAt = Time.time;
        hurtHasDir = hasDir; hurtFrom = from;
    }

    static float CurrentHurt() { return hurt * Mathf.Clamp01(1f - (Time.time - hurtAt) / 1.1f); }

    public static void ClearScreenBlood() { hurt = 0f; hurtAt = -99f; }

    // Chamado no OnGUI do HUD (vw x vh = tela virtual). lowHp = 0..1 quando a vida esta baixa (pulsa).
    public static void DrawScreenBlood(float vw, float vh, float lowHp = 0f)
    {
        HurtAssets();
        float h = CurrentHurt();
        float pulse = lowHp > 0f ? lowHp * (0.55f + 0.25f * Mathf.Sin(Time.time * 5f)) : 0f;
        float a = Mathf.Clamp01(Mathf.Max(h, pulse));
        if (a < 0.01f) return;
        Color old = GUI.color;
        GUI.color = new Color(0.85f, 0.02f, 0.04f, a * 0.85f);
        GUI.DrawTexture(new Rect(0f, 0f, vw, vh), vignetteTex, ScaleMode.StretchToFill, true);
        // Lado de onde veio o tiro brilha mais forte.
        if (hurtHasDir && h > 0.01f && Camera.main != null)
        {
            Transform c = Camera.main.transform;
            Vector3 to = hurtFrom - c.position; to.y = 0f;
            Vector3 f = c.forward; f.y = 0f;
            if (to.sqrMagnitude > 0.01f && f.sqrMagnitude > 0.01f)
            {
                float ang = Vector3.SignedAngle(f, to, Vector3.up);   // + direita, - esquerda
                float w = vw * 0.22f, hh = vh * 0.3f;
                GUI.color = new Color(0.9f, 0.02f, 0.04f, h * 0.9f);
                if (ang < -30f && ang > -150f) GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, w, vh), edgeTex, new Rect(0f, 0f, 1f, 1f), true);
                if (ang > 30f && ang < 150f) GUI.DrawTextureWithTexCoords(new Rect(vw - w, 0f, w, vh), edgeTex, new Rect(1f, 0f, -1f, 1f), true);
                if (Mathf.Abs(ang) >= 120f) GUI.DrawTextureWithTexCoords(new Rect(0f, vh - hh, vw, hh), edgeVTex, new Rect(0f, 0f, 1f, 1f), true);
            }
        }
        GUI.color = old;
    }
}

// Mancha de sangue no cenario: abre rapido (ou devagar, na poca), fica um tempo e some.
public class BloodDecal : MonoBehaviour
{
    public float size = 0.5f, life = 30f, grow = 0.15f;
    float age;
    Renderer rend;
    MaterialPropertyBlock mpb;
    Color baseCol;

    void Start()
    {
        rend = GetComponent<Renderer>();
        baseCol = rend.sharedMaterial.color;
        transform.localScale = Vector3.one * size * 0.3f;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age < grow * 4f) transform.localScale = Vector3.one * size * Mathf.Lerp(0.3f, 1f, 1f - Mathf.Exp(-age / Mathf.Max(0.01f, grow) * 1.6f));
        float left = life - age;
        if (left < 4f)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            Color c = baseCol; c.a *= Mathf.Clamp01(left / 4f);
            mpb.SetColor("_Color", c);
            rend.SetPropertyBlock(mpb);
            if (left <= 0f) Destroy(gameObject);
        }
    }
}

// Um trecho da descarga eletrica: refaz o zigue-zague varias vezes por segundo (efeito de faisca viva).
public class ArcFx : MonoBehaviour
{
    LineRenderer glow, core;
    Vector3 a, b;
    Color col;
    float life, age, nextJitter;
    int n;
    bool main;

    public void Init(Vector3 from, Vector3 to, Color c, float lifeTime, Material m, bool isMain)
    {
        a = from; b = to; col = c; life = lifeTime; main = isMain;
        n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 0.22f) + 1, 4, 14);
        glow = Line("glow", m, isMain ? 0.22f : 0.12f);
        core = Line("core", m, isMain ? 0.05f : 0.03f);
        Jitter();
        Apply(1f);
        Destroy(gameObject, life);
    }

    LineRenderer Line(string nm, Material m, float w)
    {
        GameObject g = new GameObject(nm);
        g.transform.SetParent(transform, false);
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.sharedMaterial = m;
        lr.positionCount = n;
        lr.useWorldSpace = true;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        AnimationCurve wc = new AnimationCurve(new Keyframe(0f, w * 0.35f), new Keyframe(0.5f, w), new Keyframe(1f, w * 0.6f));
        lr.widthCurve = wc;
        lr.widthMultiplier = 1f;
        return lr;
    }

    void Jitter()
    {
        Vector3 d = b - a;
        Vector3 side = Vector3.Cross(d.normalized, Vector3.up);
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        side.Normalize();
        Vector3 up = Vector3.Cross(side, d.normalized);
        float amp = Mathf.Min(0.18f, d.magnitude * 0.09f) * (main ? 1f : 1.3f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            float env = Mathf.Sin(t * Mathf.PI);   // pontas presas, meio solto
            Vector3 off = (side * Random.Range(-1f, 1f) + up * Random.Range(-1f, 1f)) * amp * env;
            Vector3 p = Vector3.Lerp(a, b, t) + off;
            glow.SetPosition(i, p + off * 0.3f);
            core.SetPosition(i, p);
        }
        nextJitter = age + Random.Range(0.02f, 0.04f);
    }

    void Apply(float k)
    {
        float flick = Random.Range(0.6f, 1f);
        Color g = new Color(col.r, col.g, col.b, 0.45f * k * flick);
        Color g2 = new Color(col.r, col.g, col.b, 0.15f * k * flick);
        glow.startColor = g2; glow.endColor = g;
        Color w = Color.Lerp(Color.white, col, 0.25f);
        core.startColor = new Color(w.r, w.g, w.b, 0.35f * k);
        core.endColor = new Color(w.r, w.g, w.b, 0.95f * k * flick);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= nextJitter) Jitter();
        Apply(Mathf.Clamp01(1f - age / life));
    }
}
