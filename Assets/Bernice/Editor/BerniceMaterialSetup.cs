using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BerniceMaterialSetup
{
    [MenuItem("Tools/Bernice/Adapt Materials to Current Pipeline")]
    public static void Adapt()
    {
        var pipeline=GraphicsSettings.currentRenderPipeline;
        bool urp=pipeline && pipeline.GetType().Name.Contains("Universal");
        if(pipeline && !urp)
        {
            Debug.LogWarning("Bernice: this package supplies Built-in and URP materials. HDRP requires a separate material setup.");
            return;
        }
        var shader=Shader.Find(urp?"Universal Render Pipeline/Lit":"Standard");
        if(!shader){Debug.LogError("Bernice: target shader is not installed in this project.");return;}
        foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/Bernice/Materials"}))
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            bool wasURP=material.shader && material.shader.name.Contains("Universal");
            var color=material.GetColor(wasURP?"_BaseColor":"_Color");
            var texture=material.GetTexture(wasURP?"_BaseMap":"_MainTex");
            var normal=material.GetTexture("_BumpMap");
            float smoothness=material.GetFloat(wasURP?"_Smoothness":"_Glossiness");
            bool cutout=material.name.Contains("Eyelashes") || material.name.Contains("Hidden");
            Undo.RecordObject(material,"Adapt Bernice Material");
            material.shader=shader;
            material.SetColor(urp?"_BaseColor":"_Color",color);
            material.SetTexture(urp?"_BaseMap":"_MainTex",texture);
            material.SetTexture("_BumpMap",normal);
            material.SetFloat("_BumpScale",.65f);
            material.SetFloat(urp?"_Smoothness":"_Glossiness",smoothness);
            material.SetFloat("_Metallic",0);
            if(normal)material.EnableKeyword("_NORMALMAP");
            if(cutout)
            {
                material.SetFloat(urp?"_AlphaClip":"_Mode",1);
                material.SetFloat("_Cutoff",.3f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType","TransparentCutout");
                material.renderQueue=2450;
            }
            EditorUtility.SetDirty(material);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Bernice materials ready for "+(urp?"URP":"Built-in")+".");
    }
}
