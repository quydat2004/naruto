using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NarutoGame.VFX
{
    // A small live front view leaves the player's aim and the main camera alone.
    internal sealed class SealPortrait
    {
        const int PortraitLayer = 30;
        readonly Camera _camera;
        readonly RenderTexture _image;
        readonly Material _frame;
        readonly SkinnedMeshRenderer[] _body;
        readonly int[] _layers;
        int _rendered = -1;
        float _visibility;

        public SealPortrait(Transform actor)
        {
            _body = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _layers = new int[_body.Length];
            _camera = new GameObject("Hand seal portrait").AddComponent<Camera>();
            _camera.enabled = false;
            _camera.cullingMask = 1 << PortraitLayer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.nearClipPlane = .05f;
            _camera.farClipPlane = 3f;
            _camera.useOcclusionCulling = _camera.allowHDR = _camera.allowMSAA = false;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderShadows = data.requiresColorTexture = data.requiresDepthTexture = false;
            _image = new RenderTexture(512, 288, 24, RenderTextureFormat.ARGB32);
            _camera.targetTexture = _image;
            _frame = new Material(Resources.Load<Shader>("SealPortrait"));
        }

        public void Capture(Transform actor, Vector3 head, Vector3 hands, Color tint, float age, float remaining)
        {
            _visibility = Mathf.SmoothStep(0, 1, (age - .035f) / .09f) * Mathf.SmoothStep(0, 1, remaining / .09f);
            if (_visibility < .01f) return;
            var focus = Vector3.Lerp(head, hands, .41f);
            _camera.transform.position = focus + actor.rotation * new Vector3(.14f, .065f, 1.43f);
            _camera.transform.LookAt(focus);
            _camera.fieldOfView = 28f - 2f * Mathf.SmoothStep(0, 1, age / .42f);
            _frame.SetColor("_Tint", tint);
            _frame.SetFloat("_Phase", age);
            _frame.SetFloat("_Visibility", _visibility);

            // Isolate this actor for one synchronous render, including indoors.
            // Restore layers in reverse order even if two renderers share an object.
            int count = 0;
            try
            {
                for (; count < _body.Length; count++)
                {
                    if (!_body[count]) continue;
                    var part = _body[count].gameObject;
                    _layers[count] = part.layer;
                    part.layer = PortraitLayer;
                }
                _camera.Render();
                _rendered = Time.frameCount;
            }
            finally
            {
                while (--count >= 0)
                    if (_body[count]) _body[count].gameObject.layer = _layers[count];
            }
        }

        public bool Draw(float width, float height)
        {
            if (_rendered != Time.frameCount) return false;
            float w = Mathf.Min(width * .31f, height * .54f);
            Graphics.DrawTexture(new Rect(-w * .24f * (1 - _visibility), height * .33f, w, w * .5625f), _image, _frame);
            return true;
        }

        public void Dispose()
        {
            if (_camera) Object.Destroy(_camera.gameObject);
            Object.Destroy(_image);
            Object.Destroy(_frame);
        }
    }
}
