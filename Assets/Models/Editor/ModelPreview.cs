using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>一次性预览：把两个鸣潮模型渲染成 PNG，检查贴图与姿势是否正确。</summary>
[InitializeOnLoad]
public static class ModelPreview
{
    const string Marker = "Assets/Models/.preview_done";

    static ModelPreview()
    {
        if (!File.Exists(Marker)) EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Marker)) return;

        try
        {
            Render("Assets/Models/QianXiao/QianXiao.prefab", @"D:\Tools\_build\qianxiao.png");
            Render("Assets/Models/ChangLi/ChangLi.prefab", @"D:\Tools\_build\changli.png");
        }
        catch (Exception e)
        {
            Debug.LogError("[PREVIEW] " + e);
        }

        File.WriteAllText(Marker, "done");
        AssetDatabase.ImportAsset(Marker);
    }

    static void Render(string prefabPath, string outPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[PREVIEW] missing " + prefabPath);
            return;
        }

        var previousActive = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture rt = null;

        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            SceneManager.MoveGameObjectToScene(instance, scene);
            instance.transform.position = Vector3.zero;

            const int layer = 31;
            foreach (var t in instance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            var toWorld = instance.transform.localToWorldMatrix;
            bool has = false;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
                if (mesh == null) continue;

                var m = toWorld * r.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var wp = m.MultiplyPoint3x4(v);
                    if (!has) { b = new Bounds(wp, Vector3.zero); has = true; }
                    else b.Encapsulate(wp);
                }
            }

            if (!has) { Debug.LogWarning("[PREVIEW] no bounds " + prefabPath); return; }

            float height = Mathf.Max(b.size.y, 0.1f);
            var focus = b.center;

            var lightGo = new GameObject("L");
            SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.color = new Color(1f, 0.97f, 0.94f);
            lightGo.transform.rotation = Quaternion.Euler(26f, 200f, 0f);

            var fillGo = new GameObject("F");
            SceneManager.MoveGameObjectToScene(fillGo, scene);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.4f;
            fill.color = new Color(0.86f, 0.9f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(8f, 25f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.37f, 0.4f);
            RenderSettings.skybox = null;

            var camGo = new GameObject("C");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 200f;
            camGo.transform.position = focus + new Vector3(0f, height * 0.05f, height * 2.4f);
            camGo.transform.LookAt(focus + new Vector3(0f, height * 0.02f, 0f));

            rt = new RenderTexture(900, 1200, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[PREVIEW] wrote " + outPath + " size=" + b.size);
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
