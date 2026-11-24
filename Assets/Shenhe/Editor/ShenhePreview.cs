using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShenheImport
{
    /// <summary>
    /// Renders a preview of Assets/Shenhe/Shenhe.prefab to a PNG once, so the
    /// import can be eyeballed without opening the scene. Menu: Tools/Shenhe/Render Preview.
    /// </summary>
    [InitializeOnLoad]
    public static class ShenhePreview
    {
        const string PrefabPath = "Assets/Shenhe/Shenhe.prefab";
        const string MarkerPath = "Assets/Shenhe/.preview_done";
        const string OutPath = @"D:\Tools\_build\shenhe_preview.png";

        static ShenhePreview()
        {
            if (File.Exists(MarkerPath) || !File.Exists(PrefabPath)) return;
            EditorApplication.delayCall += Render;
        }

        [MenuItem("Tools/Shenhe/Render Preview")]
        public static void Render()
        {
            if (!File.Exists(PrefabPath))
            {
                Debug.LogWarning("[Shenhe] no prefab yet");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var previousActive = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            GameObject instance = null;
            GameObject camGo = null;
            GameObject lightGo = null;
            RenderTexture rt = null;

            try
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                SceneManager.MoveGameObjectToScene(instance, scene);
                instance.transform.position = Vector3.zero;

                // The user's own scene is still loaded, so isolate the model on a
                // dedicated layer and render only that layer.
                const int PreviewLayer = 31;
                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer = PreviewLayer;
                }

                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    Debug.LogWarning("[Shenhe] prefab has no renderers");
                    return;
                }

                // renderer.bounds is unreliable for an un-posed SkinnedMeshRenderer in
                // edit mode, so measure the bind-pose mesh vertices instead.
                bool hasBounds = false;
                Bounds b = new Bounds(Vector3.zero, Vector3.zero);
                var toWorld = instance.transform.localToWorldMatrix;
                foreach (var r in renderers)
                {
                    Mesh mesh = null;
                    if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                    else if (r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
                    if (mesh == null) continue;

                    var verts = mesh.vertices;
                    var m = toWorld * r.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var wp = m.MultiplyPoint3x4(verts[i]);
                        if (!hasBounds) { b = new Bounds(wp, Vector3.zero); hasBounds = true; }
                        else b.Encapsulate(wp);
                    }
                }
                if (!hasBounds)
                {
                    Debug.LogWarning("[Shenhe] could not measure mesh bounds");
                    return;
                }

                float height = Mathf.Max(b.size.y, 0.1f);
                var focus = b.center;
                Debug.Log("[Shenhe] bounds size=" + b.size + " center=" + focus);

                lightGo = new GameObject("PreviewLight");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                light.color = new Color(1f, 0.97f, 0.93f);
                lightGo.transform.rotation = Quaternion.Euler(28f, 200f, 0f);

                var fillGo = new GameObject("PreviewFill");
                SceneManager.MoveGameObjectToScene(fillGo, scene);
                var fill = fillGo.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.intensity = 0.45f;
                fill.color = new Color(0.85f, 0.9f, 1f);
                fillGo.transform.rotation = Quaternion.Euler(10f, 20f, 0f);

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.34f, 0.35f, 0.38f);
                RenderSettings.skybox = null;

                camGo = new GameObject("PreviewCam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.cullingMask = 1 << 31;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);
                cam.fieldOfView = 26f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 200f;
                camGo.transform.position = focus + new Vector3(0f, height * 0.06f, height * 2.35f);
                camGo.transform.LookAt(focus + new Vector3(0f, height * 0.02f, 0f));

                rt = new RenderTexture(900, 1200, 24, RenderTextureFormat.ARGB32);
                rt.antiAliasing = 4;
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                cam.targetTexture = null;

                Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
                File.WriteAllBytes(OutPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);

                File.WriteAllText(MarkerPath, "done");
                Debug.Log("[Shenhe] preview written: " + OutPath);
            }
            catch (Exception e)
            {
                Debug.LogError("[Shenhe] preview failed: " + e);
            }
            finally
            {
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                if (scene.IsValid())
                {
                    if (previousActive.IsValid()) SceneManager.SetActiveScene(previousActive);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
