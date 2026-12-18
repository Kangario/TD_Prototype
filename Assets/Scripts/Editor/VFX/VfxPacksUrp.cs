// Переводит материалы купленных VFX-паков (Hovl Studio, Matthew Guz) со встроенных шейдеров на URP:
//   Mobile/Particles (Wallcoeur) -> Universal Render Pipeline/Particles/Unlit
//   Particles/Standard Unlit   -> Universal Render Pipeline/Particles/Unlit
//   Particles/Standard Surface -> Universal Render Pipeline/Particles/Lit
//   Standard                   -> Universal Render Pipeline/Lit
// Текстура, цвет (с HDR), режим смешивания, culling, мягкие частицы и искажение переносятся.
// Меню: Tools → P1 Art → VFX Packs → URP. Повторный запуск безопасен: уже переведённые материалы пропускаются.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class VfxPacksUrp
{
    public static readonly string[] Folders =
    {
        "Assets/Hovl Studio/Magic effects pack",
        "Assets/Matthew Guz/Select Character",
        "Assets/VFXPACK_IMPACT_WALLCOEUR_FreeVersion",
    };

    [MenuItem("Tools/P1 Art/VFX Packs → URP")]
    public static void ConvertAll()
    {
        int converted = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", Folders))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material != null && Convert(material))
            {
                EditorUtility.SetDirty(material);
                converted++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[VfxPacksUrp] материалов переведено на URP: {converted}");
    }

    public static bool Convert(Material m)
    {
        string name = m.shader != null ? m.shader.name : "";
        switch (name)
        {
            case "Mobile/Particles/Additive":
            case "Mobile/Particles/Alpha Blended":
                Particle(m, "Universal Render Pipeline/Particles/Unlit", name.EndsWith("Additive") ? 2 : 0);
                return true;
            case "Particles/Standard Unlit": Particle(m, "Universal Render Pipeline/Particles/Unlit"); return true;
            case "Particles/Standard Surface": Particle(m, "Universal Render Pipeline/Particles/Lit"); return true;
            case "Standard": Lit(m); return true;
            default: return false;
        }
    }

    static void Particle(Material m, string shader, int mobileBlend = -1)
    {
        Texture tex = m.GetTexture("_MainTex");
        Vector2 tiling = m.GetTextureScale("_MainTex"), offset = m.GetTextureOffset("_MainTex");
        Color color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
        Color emission = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
        Texture emissionMap = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
        Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
        int mode = (int)Get(m, "_Mode", 2);
        var src = (BlendMode)Get(m, "_SrcBlend", 5);
        var dst = (BlendMode)Get(m, "_DstBlend", 10);
        float cull = Get(m, "_Cull", 2);
        float colorMode = Get(m, "_ColorMode", 0);
        bool soft = Get(m, "_SoftParticlesEnabled", 0) > .5f;
        float near = Get(m, "_SoftParticlesNearFadeDistance", 0), far = Get(m, "_SoftParticlesFarFadeDistance", 1);
        bool distortion = Get(m, "_DistortionEnabled", 0) > .5f;
        float distortionStrength = Get(m, "_DistortionStrength", 1), distortionBlend = Get(m, "_DistortionBlend", .5f);
        bool flipbook = Get(m, "_FlipbookMode", 0) > .5f;
        bool cutout = mode == 1;
        bool opaque = mode == 0 || (src == BlendMode.One && dst == BlendMode.Zero);

        m.shader = Shader.Find(shader);
        m.shaderKeywords = new string[0];
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetTextureOffset("_BaseMap", offset);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Cull", cull);
        m.SetFloat("_ColorMode", colorMode);
        m.SetFloat("_FlipbookBlending", flipbook ? 1 : 0);
        if (flipbook) m.EnableKeyword("_FLIPBOOKBLENDING_ON");
        if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
        if (emission.maxColorComponent > 0 || emissionMap != null)
        {
            m.SetColor("_EmissionColor", emission);
            if (emissionMap != null) m.SetTexture("_EmissionMap", emissionMap);
            m.EnableKeyword("_EMISSION");
        }

        // режим смешивания URP: 0 Alpha, 1 Premultiply, 2 Additive, 3 Multiply
        int blend = dst == BlendMode.One ? 2
            : src == BlendMode.One && dst == BlendMode.OneMinusSrcAlpha ? 1
            : src == BlendMode.DstColor ? 3 : 0;
        if (mobileBlend >= 0)
        {
            opaque = false;
            blend = mobileBlend;
            m.SetFloat("_Cull", 0);
        }
        if (opaque) Opaque(m, cutout);
        else Transparent(m, blend);

        m.SetFloat("_SoftParticlesEnabled", soft && !opaque ? 1 : 0);
        m.SetFloat("_SoftParticlesNearFadeDistance", near);
        m.SetFloat("_SoftParticlesFarFadeDistance", far);
        m.SetVector("_SoftParticleFadeParams", new Vector4(near, far > near ? 1f / (far - near) : 0, 0, 0));
        if (soft && !opaque) m.EnableKeyword("_SOFTPARTICLES_ON");

        m.SetFloat("_DistortionEnabled", distortion ? 1 : 0);
        m.SetFloat("_DistortionStrength", distortionStrength);
        m.SetFloat("_DistortionBlend", distortionBlend);
        m.SetFloat("_DistortionStrengthScaled", distortionStrength * .1f);
        if (distortion) m.EnableKeyword("_DISTORTION_ON");

        switch ((int)colorMode)
        {
            case 1: m.EnableKeyword("_COLOROVERLAY_ON"); break;
            case 2: m.EnableKeyword("_COLORCOLOR_ON"); break;
            case 3: m.EnableKeyword("_COLORADDSUBDIFF_ON"); m.SetVector("_BaseColorAddSubDiff", new Vector4(1, 0, 0, 0)); break;
            case 4: m.EnableKeyword("_COLORADDSUBDIFF_ON"); m.SetVector("_BaseColorAddSubDiff", new Vector4(-1, 0, 0, 0)); break;
            case 5: m.EnableKeyword("_COLORADDSUBDIFF_ON"); m.SetVector("_BaseColorAddSubDiff", new Vector4(1, 1, 0, 0)); break;
        }
    }

    static void Lit(Material m)
    {
        Texture tex = m.GetTexture("_MainTex");
        Color color = m.GetColor("_Color");
        Texture bump = m.GetTexture("_BumpMap");
        Texture metallic = m.GetTexture("_MetallicGlossMap");
        Color emission = m.GetColor("_EmissionColor");
        Texture emissionMap = m.GetTexture("_EmissionMap");
        float smoothness = Get(m, "_Glossiness", .5f), metal = Get(m, "_Metallic", 0);
        bool emissive = m.IsKeywordEnabled("_EMISSION");

        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.shaderKeywords = new string[0];
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metal);
        if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
        if (metallic != null) { m.SetTexture("_MetallicGlossMap", metallic); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
        if (emissive)
        {
            m.SetColor("_EmissionColor", emission);
            m.SetTexture("_EmissionMap", emissionMap);
            m.EnableKeyword("_EMISSION");
        }
        Opaque(m, false);
    }

    static void Opaque(Material m, bool cutout)
    {
        m.SetFloat("_Surface", 0);
        m.SetFloat("_AlphaClip", cutout ? 1 : 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.One);
        m.SetFloat("_DstBlend", (float)BlendMode.Zero);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
        m.SetFloat("_ZWrite", 1);
        if (cutout) m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : "Opaque");
        m.renderQueue = cutout ? (int)RenderQueue.AlphaTest : -1;
    }

    static void Transparent(Material m, int blend)
    {
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", blend);
        m.SetFloat("_AlphaClip", 0);
        BlendMode src, dst, srcA, dstA;
        switch (blend)
        {
            case 1: src = BlendMode.One; dst = BlendMode.OneMinusSrcAlpha; srcA = BlendMode.One; dstA = BlendMode.OneMinusSrcAlpha;
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); break;
            case 2: src = BlendMode.SrcAlpha; dst = BlendMode.One; srcA = BlendMode.One; dstA = BlendMode.One; break;
            case 3: src = BlendMode.DstColor; dst = BlendMode.Zero; srcA = BlendMode.Zero; dstA = BlendMode.One;
                m.EnableKeyword("_ALPHAMODULATE_ON"); break;
            default: src = BlendMode.SrcAlpha; dst = BlendMode.OneMinusSrcAlpha; srcA = BlendMode.One; dstA = BlendMode.OneMinusSrcAlpha; break;
        }
        m.SetFloat("_SrcBlend", (float)src);
        m.SetFloat("_DstBlend", (float)dst);
        m.SetFloat("_SrcBlendAlpha", (float)srcA);
        m.SetFloat("_DstBlendAlpha", (float)dstA);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    static float Get(Material m, string property, float fallback) =>
        m.HasProperty(property) ? m.GetFloat(property) : fallback;
}
