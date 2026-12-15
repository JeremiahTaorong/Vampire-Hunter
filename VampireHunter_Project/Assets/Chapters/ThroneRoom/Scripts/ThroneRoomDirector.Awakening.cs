using UnityEngine;

namespace VampireHunter.Finale
{

public partial class ThroneRoomDirector
{
    ThroneRoomAwakeningCinematic awakening;
    internal bool BloodScoreActive => stage==ChapterStage.BossFight && boss &&
        boss.CurrentPhase==ThroneRoomBoss.Phase.BloodAwakening && (!IsAwakeningCinematic || awakening.HasErupted);
    public bool IsAwakeningCinematic => awakening != null && awakening.IsPlaying;

    public void OnBossPhaseChanged()
    {
        StopChapterVoice();
        var mentor = boss.GetComponent<ThroneRoomPresentation>();
        if (chapterCamera == null || mentor == null || player == null || stage != ChapterStage.BossFight)
        {
            PlayAwakeningImpact();
            FinishAwakening();
            return;
        }

        boss.ShowAwakeningWard(false);
        player.SuspendForAltar();
        if (awakening == null) awakening = gameObject.AddComponent<ThroneRoomAwakeningCinematic>();
        awakening.Play(mentor, chapterCamera, PlayAwakeningImpact, FinishAwakening);
    }

    void PlayAwakeningImpact()
    {
        boss.ShowAwakeningWard(true);
        ThroneEmbers.Bloom(boss);
        var mentor = boss.GetComponent<ThroneRoomPresentation>();
        Vector3 chest = mentor != null ? mentor.AwakeningChest : boss.transform.position + Vector3.up * 1.2f;
        if (atmosphere != null) atmosphere.Awaken(chest, boss.transform.position.y);
        else ThroneRoomDuelBurst.ContactFlash(chest, new Color(1f, 0.12f, 0.18f, 1.5f), 1.1f);
    }

    void FinishAwakening()
    {
        interactionOpenedFrame = Time.frameCount;
        ShowMessage(CourtyardText.Get("Cross the red seal with Blood Mist Dash [C].", "按 [C] 使用血雾冲刺穿过红线。"));
    }

    void DrawAwakeningCinematic()
    {
        var screen = new Rect(0f, 0f, Screen.width, Screen.height);
        if (Event.current.type == EventType.Repaint && awakening.PortraitStrength > 0f)
        {
            Material portrait = awakening.PortraitMaterial;
            if (portrait != null) Graphics.DrawTexture(screen, Texture2D.whiteTexture, portrait);
        }
        float bar = Screen.height * 0.103f * awakening.Letterbox;
        Fill(new Rect(0f, 0f, Screen.width, bar), Color.black);
        Fill(new Rect(0f, Screen.height - bar, Screen.width, bar), Color.black);

        if (awakening.Subtitle != null)
            DrawCaption(Elias, awakening.Subtitle, Mathf.Max(CaptionInset, bar * 0.58f));
        if (awakening.TitleOpacity > 0f)
        {
            PrepareCaptions();
            var title = new Rect(0f, Screen.height * 0.70f, Screen.width, Screen.height * 0.14f);
            ShadowLabel(title, CourtyardText.Get("BLOOD SOURCE AWAKENING","血源觉醒"), endingTitleStyle,
                WithCaptionAlpha(Ivory, awakening.TitleOpacity));
        }
        if (awakening.Fade > 0f)
            Fill(screen, new Color(0f, 0f, 0f, awakening.Fade));
    }

    static Color WithCaptionAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
}
}
