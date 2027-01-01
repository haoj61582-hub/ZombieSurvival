using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.Gameplay
{
    /// <summary>
    /// 等距摄像机：固定从西南方向斜 30° 俯视（不旋转），平滑跟随目标所在楼层，鼠标滚轮缩放。
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public float smoothTime = 0.12f;
        [Tooltip("镜头对准角色身体的高度（格）")]
        public float lookHeight = 0.8f;
        public float distance = 60f;

        [Header("滚轮缩放（正交尺寸 = 屏幕高度的一半，单位：格）")]
        public float minSize = 3f;
        public float maxSize = 12f;
        public float zoomStep = 0.12f;

        // kept for compatibility with older scenes
        [HideInInspector] public Vector2 offset;
        [HideInInspector] public float pixelsPerUnit = 96f;
        [HideInInspector] public bool pixelSnap;

        Vector3 _vel;
        Vector3 _pos;
        Camera _cam;
        FloorAgent _agent;
        float _targetSize;

        void Start()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null)
            {
                _cam.orthographic = true;
                _cam.nearClipPlane = 0.3f;
                _cam.farClipPlane = distance * 2.5f;
                _cam.transparencySortMode = TransparencySortMode.Default;
                if (GetComponent<PixelateEffect>() == null) gameObject.AddComponent<PixelateEffect>();
            }
            _targetSize = _cam != null ? _cam.orthographicSize : 5f;
            _pos = Want();
            Place();
        }

        Vector3 Want()
        {
            if (target == null) return _pos;
            if (_agent == null) _agent = target.GetComponent<FloorAgent>();
            int lv = _agent != null ? _agent.level : 0;
            return new Vector3(target.position.x, target.position.y, IsoView.LevelZ(lv) - lookHeight);
        }

        void Place()
        {
            transform.rotation = IsoView.CameraRotation;
            transform.position = _pos - IsoView.ViewDir * distance;
        }

        void LateUpdate()
        {
            if (_cam != null)
            {
                float s = Input.mouseScrollDelta.y;
                if (Mathf.Abs(s) > 0.01f) _targetSize = Mathf.Clamp(_targetSize * (1f - s * zoomStep), minSize, maxSize);
                _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _targetSize, 1f - Mathf.Exp(-14f * Time.deltaTime));
            }
            if (target == null) return;
            _pos = Vector3.SmoothDamp(_pos, Want(), ref _vel, smoothTime);
            Place();
        }
    }
}
