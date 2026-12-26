using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Core
{
    /// <summary>
    /// The sky dome (Art/Shaders/Resources/Sky.shader): one sphere whose shader pins it to whichever camera draws it, at
    /// the far plane, after the opaque world. Its colours, sun, moon, stars and dust bands are globals set by
    /// <see cref="Look"/> (from DayCycle). Made once by DayCycle; every camera (player, menu, cinematic, spectator) sees it.
    /// </summary>
    public class Sky : MonoBehaviour
    {
        private static Sky instance;

        public static void Ensure()
        {
            if (instance != null) return;
            Shader shader = Shader.Find("HazardPay/Sky");
            if (shader == null)
            {
                Debug.LogWarning("[Sky] HazardPay/Sky shader not found");
                return;
            }
            var go = new GameObject("SkyDome");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            instance = go.AddComponent<Sky>();

            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh mesh = Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            if (Application.isPlaying) Destroy(temp); else DestroyImmediate(temp);
            mesh.name = "SkyDome";
            // The shader places the dome on the camera, so it must never be culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = new Material(shader) { name = "HP_Sky" };
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
