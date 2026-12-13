using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>Plays over the old icon while the HUD shows the updated inventory underneath.</summary>
    public sealed class SkillLossShatter : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float crackSeconds = 0.24f;
        [SerializeField, Min(0.05f)] private float shatterSeconds = 0.38f;
        [SerializeField] private AudioClip crackClip;
        [SerializeField] private AudioClip shatterClip;
        [SerializeField, Range(0f, 1f)] private float volume = 0.55f;

        private static readonly Color CrackColor = new(0.8f, 0.96f, 1f, 0.96f);
        private readonly RectTransform[] cracks = new RectTransform[SkillLossShards.Rim.Length * 2];
        private SkillLossShards icon;
        private AudioSource audioSource;
        private RectTransform overlay;
        private float elapsed;
        private bool shattered;
        private bool paused;

        public void Play(Sprite lostIcon, bool preserveAspect)
        {
            overlay = (RectTransform)transform;
            icon = AddGraphic<SkillLossShards>("LostIcon");
            icon.rectTransform.anchorMin = Vector2.zero;
            icon.rectTransform.anchorMax = Vector2.one;
            icon.rectTransform.offsetMin = Vector2.zero;
            icon.rectTransform.offsetMax = Vector2.zero;
            icon.sprite = lostIcon;
            icon.preserveAspect = preserveAspect;
            icon.color = lostIcon != null ? Color.white : new Color(0.27f, 0.48f, 0.58f);

            for (var i = 0; i < cracks.Length; i++)
            {
                var line = AddGraphic<UnityEngine.UI.Image>("Crack");
                line.color = CrackColor;
                cracks[i] = line.rectTransform;
                cracks[i].pivot = new Vector2(0f, 0.5f);
            }

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            DrawCracks(0f);
        }

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (paused) audioSource.Pause();
            else audioSource.UnPause();
        }

        private void Update()
        {
            if (paused || Time.deltaTime <= 0f || icon == null) return;
            if (elapsed == 0f && crackClip != null)
            {
                if (SoulSfx.IsAvailable) SoulSfx.Play("skill.loss_crack", volume * 2f);
                else audioSource.PlayOneShot(crackClip, volume);
            }
            elapsed += Time.deltaTime;
            if (elapsed < crackSeconds)
            {
                DrawCracks(Mathf.SmoothStep(0f, 1f, elapsed / crackSeconds));
                return;
            }

            if (!shattered)
            {
                shattered = true;
                foreach (var line in cracks) line.gameObject.SetActive(false);
                if (shatterClip != null)
                {
                    if (SoulSfx.IsAvailable) SoulSfx.Play("skill.loss_shatter", volume * 2f);
                    else audioSource.PlayOneShot(shatterClip, volume);
                }
            }

            var progress = Mathf.Clamp01((elapsed - crackSeconds) / shatterSeconds);
            icon.SetShatterProgress(progress);
            if (progress >= 1f && !audioSource.isPlaying) Destroy(gameObject);
        }

        private void DrawCracks(float progress)
        {
            var rect = overlay.rect;
            var origin = Rect.NormalizedToPoint(rect, SkillLossShards.Impact);
            var width = Mathf.Clamp(rect.width * 0.045f, 0.8f, 2f);
            for (var i = 0; i < SkillLossShards.Rim.Length; i++)
            {
                var tip = Rect.NormalizedToPoint(rect, SkillLossShards.Rim[i]);
                var direction = tip - origin;
                var offset = new Vector2(-direction.y, direction.x) * (i % 2 == 0 ? 0.08f : -0.08f);
                var bend = origin + direction * 0.5f + offset;
                var growth = Mathf.Clamp01(progress * 1.45f - (i % 3) * 0.18f);
                SetLine(cracks[i * 2], origin, Vector2.Lerp(origin, bend, growth * 2f), width);
                SetLine(cracks[i * 2 + 1], bend, Vector2.Lerp(bend, tip, growth * 2f - 1f), width * 0.7f);
            }
        }

        private static void SetLine(RectTransform line, Vector2 from, Vector2 to, float width)
        {
            var delta = to - from;
            line.anchoredPosition = from;
            line.sizeDelta = new Vector2(delta.magnitude, width);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private T AddGraphic<T>(string graphicName) where T : UnityEngine.UI.Graphic
        {
            var child = new GameObject(graphicName, typeof(RectTransform));
            child.transform.SetParent(transform, false);
            var graphic = child.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }
    }
}
