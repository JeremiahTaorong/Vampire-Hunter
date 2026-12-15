using UnityEngine;
using VampireCombatTest;

namespace VampireHunter.Crypt
{
    // Sweeping camera reveal of the crypt and the glowing ancient blood seal on arrival.
    [DefaultExecutionOrder(43)]
    public sealed class CryptEntranceCinematic : MonoBehaviour
    {
        const float Duration = 6.8f;
        static CryptEntranceCinematic active;
        static int releasedFrame = -1;
        public static bool IsPlaying => active;
        public static bool BlocksInput => IsPlaying || Time.frameCount <= releasedFrame;

        CryptChapter chapter;
        CryptCombatDriver driver;
        Camera view;
        CombatFighter hunter;
        AudioSource score;
        Vector3 playerPos, sealPos, forwardDir, sideDir, returnPos;
        Quaternion returnRot;
        float originalFov, elapsed;

        public static void Begin(CryptChapter owner)
        {
            if (active || !owner) return;
            var cam = Camera.main;
            if (!cam) return;
            var reveal = owner.gameObject.AddComponent<CryptEntranceCinematic>();
            reveal.StartReveal(owner, cam);
        }

        void StartReveal(CryptChapter owner, Camera cam)
        {
            active = this;
            chapter = owner;
            driver = owner.GetComponent<CryptCombatDriver>();
            view = cam;
            hunter = driver ? driver.Fighter : null;
            playerPos = owner.transform.position;
            sealPos = owner.sealGlow ? owner.sealGlow.transform.position
                : (owner.transform.position + Vector3.forward * 14f);
            Vector3 delta = Vector3.ProjectOnPlane(sealPos - playerPos, Vector3.up);
            forwardDir = delta.sqrMagnitude > .01f ? delta.normalized : Vector3.forward;
            sideDir = Vector3.Cross(Vector3.up, forwardDir);
            originalFov = view.fieldOfView;

            if (driver && driver.Arena)
                driver.Arena.TickChapterCamera(0f);
            returnPos = view.transform.position;
            returnRot = view.transform.rotation;

            elapsed = 0f;
            if (hunter && hunter.Alive) hunter.StandForConversation(sealPos);

            var ambience = Resources.Load<AudioClip>("ChapterReveal/PrologueAmbience");
            if (ambience && !ChapterPassage.Descending)
            {
                score = gameObject.AddComponent<AudioSource>();
                score.clip = ambience;
                score.spatialBlend = 0f;
                score.volume = 0f;
                score.Play();
            }
        }

        void LateUpdate()
        {
            if (active != this) return;
            if (chapter && chapter.SessionBlocked) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime,.1f);
            if (elapsed >= Duration || (elapsed > 1.0f && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space))))
            {
                Finish();
                return;
            }

            if (score) score.volume = .24f * Ease(0f, 1.2f, elapsed) * (1f - Ease(5.2f, Duration, elapsed));
            if (hunter && hunter.Alive) hunter.EvaluateVisual(Time.unscaledDeltaTime);

            if (elapsed < 2.8f)
            {
                float t = Ease(0f, 2.8f, elapsed);
                Vector3 eye = playerPos - forwardDir * Mathf.Lerp(2.8f, 1.4f, t) - sideDir * Mathf.Lerp(1.2f, 2.2f, t)
                    + Vector3.up * Mathf.Lerp(1.8f, 4.4f, t);
                Vector3 focus = Vector3.Lerp(playerPos + Vector3.up * 1.4f + forwardDir * 4f,
                    sealPos + Vector3.up * 1.1f, t);
                Frame(eye, focus, Mathf.Lerp(originalFov, 44f, t));
            }
            else if (elapsed < 5.2f)
            {
                float t = Ease(2.8f, 5.2f, elapsed);
                Vector3 eye = Vector3.Lerp(
                    sealPos - forwardDir * 6.8f - sideDir * 3.0f + Vector3.up * 3.4f,
                    sealPos - forwardDir * 4.2f + sideDir * 1.8f + Vector3.up * 2.1f, t);
                Vector3 focus = sealPos + Vector3.up * .85f;
                Frame(eye, focus, Mathf.Lerp(44f, 38f, t));
            }
            else
            {
                float t = Ease(5.2f, Duration, elapsed);
                Vector3 closeEye = sealPos - forwardDir * 4.2f + sideDir * 1.8f + Vector3.up * 2.1f;
                Quaternion closeRot = Quaternion.LookRotation((sealPos + Vector3.up * .85f) - closeEye);
                view.transform.SetPositionAndRotation(
                    Vector3.Lerp(closeEye, returnPos, t),
                    Quaternion.Slerp(closeRot, returnRot, t));
                view.fieldOfView = Mathf.Lerp(38f, originalFov, t);
            }
        }

        void Frame(Vector3 pos, Vector3 focus, float fov)
        {
            view.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus - pos));
            view.fieldOfView = fov;
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        void Finish()
        {
            if (active == this) active = null;
            releasedFrame = Time.frameCount + 1;
            if (view)
            {
                view.transform.SetPositionAndRotation(returnPos, returnRot);
                view.fieldOfView = originalFov;
            }
            if (driver) driver.Capture(true);
            Destroy(this);
        }

        void OnDestroy()
        {
            if (active == this) active = null;
            if (score) Destroy(score);
        }

        void OnGUI()
        {
            if (active != this || Event.current.type != EventType.Repaint) return;
            var oldMatrix = GUI.matrix;
            int depth = GUI.depth;
            GUI.matrix = Matrix4x4.identity;
            GUI.depth = -120;
            float bar = Screen.height * .085f * Ease(0f, .45f, elapsed) * (1f - Ease(5.8f, Duration, elapsed));
            StoryUi.Fill(new Rect(0f, 0f, Screen.width, bar), Color.black);
            StoryUi.Fill(new Rect(0f, Screen.height - bar, Screen.width, bar), Color.black);

            float alpha = elapsed < 3.4f
                ? Ease(.25f, .85f, elapsed) * (1f - Ease(2.9f, 3.4f, elapsed))
                : Ease(3.5f, 4.05f, elapsed) * (1f - Ease(5.8f, 6.5f, elapsed));
            if (alpha > .01f)
            {
                string line = elapsed < 3.4f
                    ? CourtyardText.Get("Beneath the library, something stirred within the seal.","藏书大厅之下，被封存的古老血脉已从内部惊动……")
                    : CourtyardText.Get("Follow the stone passage to the glowing blood seal.","循着幽暗石廊向前——调查前方散发红光的古代血印。");
                float scale = Screen.width / 2048f;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                StoryUi.Subtitle(new Rect(307, (Screen.height - bar) / scale - 100f, 1434, 76), line, alpha);
            }
            GUI.depth = depth;
            GUI.matrix = oldMatrix;
        }
    }
}
