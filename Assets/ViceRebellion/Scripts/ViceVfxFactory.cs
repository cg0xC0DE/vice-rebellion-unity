using UnityEngine;

namespace ViceRebellion
{
    public static class ViceVfxFactory
    {
        private static Material _addMat;
        private static Material _smokeMat;
        private static Texture2D _softRadialTex;
        private static Texture2D _bloodSplatTex;

        private static Texture2D SoftRadialTex
        {
            get
            {
                if (_softRadialTex == null)
                {
                    const int N = 64;
                    _softRadialTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                    _softRadialTex.wrapMode = TextureWrapMode.Clamp;
                    var cols = new Color[N * N];
                    float inv = 2f / (N - 1);
                    for (int y = 0; y < N; y++)
                    {
                        float dy = y * inv - 1f;
                        for (int x = 0; x < N; x++)
                        {
                            float dx = x * inv - 1f;
                            float r2 = dx * dx + dy * dy;
                            float a = r2 >= 1f ? 0f : Mathf.Pow(1f - r2, 1.35f);
                            cols[y * N + x] = new Color(1f, 1f, 1f, a);
                        }
                    }
                    _softRadialTex.SetPixels(cols);
                    _softRadialTex.Apply();
                }
                return _softRadialTex;
            }
        }

        private static Texture2D BloodSplatTex
        {
            get
            {
                if (_bloodSplatTex == null)
                {
                    const int N = 96;
                    _bloodSplatTex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                    _bloodSplatTex.wrapMode = TextureWrapMode.Clamp;
                    var cols = new Color[N * N];
                    float inv = 2f / (N - 1);
                    for (int y = 0; y < N; y++)
                    {
                        float dy = y * inv - 1f;
                        for (int x = 0; x < N; x++)
                        {
                            float dx = x * inv - 1f;
                            float ang = Mathf.Atan2(dy, dx);
                            float r = Mathf.Sqrt(dx * dx + dy * dy);
                            float lobe = 0.56f + 0.14f * Mathf.Sin(ang * 5f + 0.8f) + 0.08f * Mathf.Cos(ang * 9f - 1.4f);
                            float alpha = r >= 0.90f ? 0f : Mathf.Clamp01((lobe - r) * 7.5f);
                            alpha = alpha * alpha * (3f - 2f * alpha);
                            cols[y * N + x] = new Color(0.55f + 0.25f * Mathf.Clamp01(1f - r), 0.01f, 0.015f, alpha);
                        }
                    }
                    _bloodSplatTex.SetPixels(cols);
                    _bloodSplatTex.Apply();
                }
                return _bloodSplatTex;
            }
        }

        private static Material LoadOrFindMat(string resPath, string primaryShader, string fallbackShader)
        {
            var res = Resources.Load<Material>(resPath);
            if (res != null) return new Material(res);
            Shader sh = Shader.Find(primaryShader) ?? Shader.Find(fallbackShader) ?? Shader.Find("Sprites/Default");
            return new Material(sh);
        }

        private static Material AddMat
        {
            get
            {
                if (_addMat == null)
                {
                    _addMat = LoadOrFindMat("ViceMaterials/Mat_ParticlesAdd", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit");
                    _addMat.SetTexture("_BaseMap", SoftRadialTex);
                    _addMat.mainTexture = SoftRadialTex;
                    _addMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.35f, 1f));
                    _addMat.SetFloat("_Surface", 1f);
                    _addMat.SetFloat("_Blend", 2f); // Additive
                    _addMat.SetFloat("_ZWrite", 0f);
                    _addMat.renderQueue = 3000;
                    _addMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                }
                return _addMat;
            }
        }

        private static Material SmokeMat
        {
            get
            {
                if (_smokeMat == null)
                {
                    _smokeMat = LoadOrFindMat("ViceMaterials/Mat_ParticlesSmoke", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit");
                    _smokeMat.SetTexture("_BaseMap", SoftRadialTex);
                    _smokeMat.mainTexture = SoftRadialTex;
                    _smokeMat.SetColor("_BaseColor", new Color(0.24f, 0.24f, 0.26f, 0.56f));
                    _smokeMat.SetFloat("_Surface", 1f);
                    _smokeMat.SetFloat("_Blend", 0f); // Alpha blend
                    _smokeMat.SetFloat("_ZWrite", 0f);
                    _smokeMat.renderQueue = 3000;
                    _smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                }
                return _smokeMat;
            }
        }

        private static Material SolidMat
        {
            get
            {
                if (_solidMat == null)
                {
                    _solidMat = LoadOrFindMat("ViceMaterials/Mat_URPLit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit");
                }
                return _solidMat;
            }
        }
        private static Material _solidMat;

        private static ParticleSystem CreateOneShot(string name, Vector3 pos, Vector3 normal, Color startCol, Color endCol, float speed, float size, int count, float life, float gravity, bool additive)
        {
            var go = new GameObject("VFX_" + name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = life + 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.45f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = startCol;
            main.gravityModifier = gravity;
            main.maxParticles = Mathf.Max(count + 8, 32);

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.08f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(startCol, 0.55f), new GradientColorKey(endCol, 1f) },
                new[] { new GradientAlphaKey(startCol.a, 0f), new GradientAlphaKey(startCol.a * 0.88f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            var mat = new Material(additive ? AddMat : SmokeMat);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            r.material = mat;

            Object.Destroy(go, life + 1.1f);
            return ps;
        }

        public static void SpawnImpactSparks(Vector3 pos, Vector3 normal, Color tint, int count = 18)
        {
            CreateOneShot("Sparks", pos, normal, tint, new Color(1f, 0.35f, 0.05f, 0f), 11f, 0.14f, count, 0.38f, 1.4f, true);
        }

        public static void SpawnGlassShatter(Vector3 pos, Vector3 normal)
        {
            CreateOneShot("Glass", pos, normal, new Color(0.82f, 0.94f, 1f, 0.92f), new Color(0.6f, 0.85f, 1f, 0f), 7.5f, 0.16f, 26, 0.65f, 1.8f, false);
        }

        public static void SpawnMuzzleBlast(Vector3 muzzlePos, Vector3 dir)
        {
            // Compact fiery M134 muzzle-flash flame cone + sparks at lower-right barrel tip (never blinds center sightline!)
            CreateOneShot("MuzzleFlame", muzzlePos + dir * 0.06f, dir,
                new Color(1f, 0.88f, 0.36f, 1f), new Color(1f, 0.32f, 0.04f, 0f),
                8.5f, 0.26f, 12, 0.12f, -0.10f, true);
            CreateOneShot("MuzzleSparks", muzzlePos + dir * 0.10f, dir,
                new Color(1f, 0.96f, 0.55f, 1f), new Color(1f, 0.42f, 0.08f, 0f),
                17.5f, 0.11f, 14, 0.20f, 0.7f, true);
        }

        public static void SpawnBloodMist(Vector3 pos, Vector3 normal, bool lethalBurst = false)
        {
            Vector3 sprayDir = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
            // Layer 1: Dense billowing crimson blood mist cloud visible across full street
            CreateOneShot("BloodMistCloud", pos, sprayDir,
                new Color(0.84f, 0.02f, 0.03f, 0.68f),
                new Color(0.32f, 0.005f, 0.01f, 0f),
                lethalBurst ? 3.8f : 2.5f,
                lethalBurst ? 1.05f : 0.68f,
                lethalBurst ? 22 : 14,
                lethalBurst ? 1.45f : 0.90f,
                0.22f, false);

            // Layer 2: High-velocity exit-wound arterial spray droplets along bullet vector
            CreateOneShot("ArterialSpray", pos, sprayDir,
                new Color(0.95f, 0.04f, 0.05f, 0.98f),
                new Color(0.50f, 0.01f, 0.015f, 0f),
                lethalBurst ? 11.5f : 8.0f,
                lethalBurst ? 0.28f : 0.18f,
                lethalBurst ? 36 : 20,
                lethalBurst ? 1.15f : 0.75f,
                1.75f, false);

            // Layer 3: Sharp crimson ground blood pool + satellite spatters
            int splats = lethalBurst ? 3 : 1;
            for (int i = 0; i < splats; i++)
            {
                var pool = GameObject.CreatePrimitive(PrimitiveType.Quad);
                pool.name = "BloodPoolDecal";
                Vector2 off = (i == 0) ? Vector2.zero : Random.insideUnitCircle * 1.1f;
                pool.transform.position = new Vector3(pos.x + off.x, 0.044f + i * 0.002f, pos.z + off.y);
                pool.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                float sz = (i == 0) ? (lethalBurst ? Random.Range(2.1f, 2.8f) : Random.Range(0.95f, 1.35f)) : Random.Range(0.85f, 1.45f);
                pool.transform.localScale = Vector3.one * sz;
                Object.Destroy(pool.GetComponent<Collider>());
                var mat = LoadOrFindMat("ViceMaterials/Mat_ParticlesSmoke", "Universal Render Pipeline/Unlit", "Sprites/Default");
                mat.SetTexture("_BaseMap", BloodSplatTex);
                mat.mainTexture = BloodSplatTex;
                mat.SetColor("_BaseColor", new Color(0.76f, 0.018f, 0.025f, 0.96f));
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.76f, 0.018f, 0.025f, 0.96f));
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = 3000;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pool.GetComponent<Renderer>().sharedMaterial = mat;
                Object.Destroy(pool, 45f);
            }
        }

        public static void SpawnTracer(Vector3 start, Vector3 end, Color col, float width = 0.045f, float life = 0.09f)
        {
            var go = new GameObject("VFX_Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = width;
            lr.endWidth = width * 0.45f;
            lr.useWorldSpace = true;
            var mat = new Material(AddMat);
            mat.SetColor("_BaseColor", col);
            lr.material = mat;
            Object.Destroy(go, life);
        }

        public static void SpawnShellCasing(Vector3 origin, Vector3 rightDir)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "BrassCasing";
            go.transform.position = origin;
            go.transform.localScale = new Vector3(0.016f, 0.035f, 0.016f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = SolidMat;
            r.material.color = new Color(0.92f, 0.72f, 0.22f);
            r.material.SetFloat("_Metallic", 0.9f);
            Object.Destroy(go.GetComponent<Collider>());
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            rb.AddForce(rightDir * Random.Range(2.4f, 4.2f) + Vector3.up * Random.Range(1.6f, 2.8f), ForceMode.Impulse);
            rb.AddTorque(Random.onUnitSphere * 35f, ForceMode.Impulse);
            Object.Destroy(go, 1.4f);
        }

        public static GameObject SpawnHydrantWaterGeyser(Vector3 basePos)
        {
            var root = new GameObject("VFX_HydrantGeyser");
            root.transform.position = basePos;

            // Main high-pressure 8m vertical water jet
            var ps = root.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 25f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(11.5f, 14.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
            main.startColor = new Color(0.84f, 0.95f, 1f, 0.88f);
            main.gravityModifier = 1.15f;
            main.maxParticles = 450;

            var em = ps.emission;
            em.rateOverTime = 85f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7.5f;
            shape.radius = 0.09f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(AddMat);
            r.material.SetColor("_BaseColor", new Color(0.76f, 0.94f, 1f, 0.85f));

            // Mist spray cloud at top & base
            var mistGo = new GameObject("GeyserMist");
            mistGo.transform.SetParent(root.transform, false);
            mistGo.transform.localPosition = new Vector3(0f, 3.8f, 0f);
            var mp = mistGo.AddComponent<ParticleSystem>();
            var mm = mp.main;
            mm.loop = true;
            mm.startLifetime = 1.6f;
            mm.startSpeed = 2.8f;
            mm.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            mm.startColor = new Color(0.88f, 0.95f, 1f, 0.32f);
            var mem = mp.emission;
            mem.rateOverTime = 14f;
            var msh = mp.shape;
            msh.shapeType = ParticleSystemShapeType.Sphere;
            msh.radius = 0.65f;
            var mr = mp.GetComponent<ParticleSystemRenderer>();
            mr.material = new Material(SmokeMat);
            mr.material.SetColor("_BaseColor", new Color(0.9f, 0.96f, 1f, 0.34f));

            Object.Destroy(root, 45f);
            return root;
        }

        public static void SpawnVehicleSmokeAndFire(Transform parent, bool fire)
        {
            var go = new GameObject(fire ? "VFX_EngineFire" : "VFX_EngineSmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.95f, 0.65f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = fire ? 0.75f : 1.6f;
            main.startSpeed = fire ? 3.4f : 2.2f;
            main.startSize = fire ? 0.95f : 1.35f;
            main.startColor = fire ? new Color(1f, 0.42f, 0.06f, 0.95f) : new Color(0.14f, 0.14f, 0.16f, 0.78f);
            main.gravityModifier = -0.35f;
            var em = ps.emission;
            em.rateOverTime = fire ? 22f : 14f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.45f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.material = new Material(fire ? AddMat : SmokeMat);
            r.material.SetColor("_BaseColor", main.startColor.color);
        }

        public static void SpawnMassiveExplosion(Vector3 pos, float scale = 1f)
        {
            // Core radial fireball (sized cleanly so exploding SWAT van / cruiser / heli stay visible!)
            CreateOneShot("Fireball", pos + Vector3.up * 0.75f, Vector3.up, new Color(1f, 0.56f, 0.14f, 0.88f), new Color(0.9f, 0.15f, 0.02f, 0f), 7.5f * scale, 1.65f * scale, 22, 0.90f, -0.35f, true);
            // Soft billowing mushroom smoke
            CreateOneShot("ExploSmoke", pos + Vector3.up * 1.15f, Vector3.up, new Color(0.14f, 0.14f, 0.16f, 0.56f), new Color(0.05f, 0.05f, 0.06f, 0f), 6.2f * scale, 1.85f * scale, 18, 2.2f, -0.35f, false);
            // Hot metal sparks shower
            CreateOneShot("ExploSparks", pos + Vector3.up * 0.6f, Vector3.up, new Color(1f, 0.84f, 0.28f, 1f), new Color(1f, 0.25f, 0.02f, 0f), 18.0f * scale, 0.20f * scale, 36, 1.0f, 1.6f, true);

            // Flash point light
            var lgo = new GameObject("ExplosionFlashLight");
            lgo.transform.position = pos + Vector3.up * 1.8f;
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1f, 0.52f, 0.14f);
            lt.range = 24f * scale;
            lt.intensity = 45f * scale;
            Object.Destroy(lgo, 0.24f);

            // Soft feathered radial ground scorch decal (zero sharp black rectangle!)
            var scorch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            scorch.name = "ExploScorch";
            scorch.transform.position = new Vector3(pos.x, 0.04f, pos.z);
            scorch.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            scorch.transform.localScale = Vector3.one * (4.6f * scale);
            Object.Destroy(scorch.GetComponent<Collider>());
            var mat = LoadOrFindMat("ViceMaterials/Mat_ParticlesSmoke", "Universal Render Pipeline/Particles/Unlit", "Sprites/Default");
            mat.SetTexture("_BaseMap", SoftRadialTex);
            mat.mainTexture = SoftRadialTex;
            mat.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.02f, 0.68f));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            scorch.GetComponent<Renderer>().sharedMaterial = mat;
            Object.Destroy(scorch, 45f);
        }
    }
}
