using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HorrorTower.EditorTools
{
    public static class HorrorTowerMenu
    {
        const string ScenePath = "Assets/HorrorTower/HorrorTower.unity";

        [MenuItem("Horror Tower/Créer la scène de jeu")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("HorrorGame").AddComponent<HorrorGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Scène Horror Tower créée : appuyez sur Play.");
        }

        [MenuItem("Horror Tower/Construire le jeu (Windows)")]
        public static void BuildWindows()
        {
            CreateShaderRefs();
            PlayerSettings.productName = "Horror Tower";
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "../Jeu/HorrorTower.exe",
                target = BuildTarget.StandaloneWindows64,
                options = System.Environment.GetCommandLineArgs().Contains("-devbuild") ? BuildOptions.Development : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("Build Horror Tower : " + report.summary.result);
        }

        /// <summary>
        /// Matériaux de référence dans Resources : ils forcent l'inclusion du shader URP Lit
        /// et des variantes utilisées (normal map, émission, alpha clip) dans les builds.
        /// </summary>
        [MenuItem("Horror Tower/Préparer les shaders pour le build")]
        public static void CreateShaderRefs()
        {
            const string dir = "Assets/HorrorTower/Resources";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/HorrorTower", "Resources");
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            void Make(string name, params string[] kw)
            {
                string path = $"{dir}/{name}.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
                var m = new Material(sh);
                foreach (var k in kw) m.EnableKeyword(k);
                if (kw.Contains("_ALPHATEST_ON")) { m.SetFloat("_AlphaClip", 1); m.renderQueue = 2450; }
                AssetDatabase.CreateAsset(m, path);
            }
            Make("HT_Lit");
            Make("HT_LitNormal", "_NORMALMAP");
            Make("HT_LitEmission", "_EMISSION");
            Make("HT_LitAlpha", "_ALPHATEST_ON");
            string bp = $"{dir}/HT_BeamAdditive.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(bp) != null) AssetDatabase.DeleteAsset(bp);
            var beam = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            beam.SetFloat("_Surface", 1); beam.SetFloat("_Blend", 2);
            beam.SetFloat("_SrcBlend", 5); beam.SetFloat("_DstBlend", 1); beam.SetFloat("_ZWrite", 0); beam.SetFloat("_Cull", 0);
            beam.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            beam.renderQueue = 3000;
            AssetDatabase.CreateAsset(beam, bp);
            AssetDatabase.SaveAssets();
            Debug.Log("Matériaux de référence Horror Tower créés.");
        }

        // Retire la scène des Build Settings si une version précédente l'y avait ajoutée.
        public static void CleanBuildSettings()
        {
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToArray();
        }
    }
}
