using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Xunji.ProductNative
{
    // 沿用原版整张立绘，取景时裁透明边缘，保持人物原有比例。
    internal sealed class StandingPortrait : RawImage
    {
        internal Texture ChallengePortrait { get; private set; }
        internal void EnterFromLeft(RectTransform holder)=>StartCoroutine(WalkIn(holder));
        internal void ShowWoodenSword(RectTransform holder,float distance,RawImage sword)=>StartCoroutine(PresentSword(holder,distance,sword));
        private IEnumerator PresentSword(RectTransform holder,float distance,RawImage sword)
        {
            var origin=holder.anchoredPosition;var center=origin+Vector2.left*distance;
            var stage=holder.parent;
            float until=Time.unscaledTime+15;
            while(sword.texture==null || stage.Find("Yunzhou/Image")==null || stage.Find("Scene")==null)
            {
                if(Time.unscaledTime>=until)yield break;
                yield return null;
            }
            yield return WalkStage(holder,origin,center,1);
            sword.enabled=sword.texture!=null;
            yield return new WaitForSecondsRealtime(2);
            sword.enabled=false;
            yield return WalkStage(holder,center,origin,1);
        }
        private IEnumerator WalkIn(RectTransform holder)
        {
            var end=holder.anchoredPosition;
            yield return WalkStage(holder,new Vector2(-holder.rect.width,end.y),end,1);
        }

        // 原版 Stage 的 DoMoveTween 使用 easeInOutQuad。册页打开时游戏可暂停，因此按界面时间推进。
        internal static IEnumerator WalkStage(RectTransform actor,Vector2 from,Vector2 to,float duration)
        {
            float began=Time.unscaledTime;
            while(Time.unscaledTime-began<duration)
            {
                float progress=LeanTween.easeInOutQuad(0f,1f,(Time.unscaledTime-began)/duration);
                actor.anchoredPosition=Vector2.LerpUnclamped(from,to,progress);
                yield return null;
            }
            actor.anchoredPosition=to;
        }

        // S0017_03 中龙湘先听来人说话，随后出言喝止，原版此时切换到持剑立绘。
        internal void PlayRainEncounter(Texture challenge, Rect normalBounds, float width, float height, bool front)
        {
            if (challenge == null || !isActiveAndEnabled) return;
            ChallengePortrait = challenge;
            StartCoroutine(RainEncounter(texture, normalBounds, width, height, front));
        }

        private IEnumerator RainEncounter(Texture normal, Rect normalBounds, float width, float height, bool front)
        {
            yield return new WaitForSecondsRealtime(1.4f);
            var swordBounds = new Rect(94f / 1340, 359f / 1700, 1145f / 1340, 1341f / 1700);
            Pose(ChallengePortrait, swordBounds, width, height, false, front, false);
            yield return new WaitForSecondsRealtime(1.05f);
            Pose(normal, normalBounds, width, height, false, front, false);
        }

        internal void Pose(Texture normal, Rect bounds, float width, float height, bool card, bool front, bool rainEntrance)
        {
            texture = normal;
            raycastTarget = false;
            uvRect = new Rect(bounds.x, 1f - bounds.yMax, bounds.width, bounds.height);
            float ratio = normal.width * bounds.width / (normal.height * bounds.height);
            // 墨卷设计稿按去除透明留白后的立绘定尺寸。事件图高 330，人物高 300/250，向下出画 40。
            // 横卷小像给发髻留出纸边，独立于大图的站位。
            float artHeight = height * (card ? 1.70f : (front ? 300f : 250f) / 330f);
            // 横卷按实际可见宽度约束斗笠等宽形轮廓，仍等比取景。
            artHeight = Mathf.Min(artHeight, width * (card ? .94f : .98f) / ratio);
            float artWidth = artHeight * ratio;
            float top = card ? height * .078f : height * (1f + 40f / 330f) - artHeight;
            rectTransform.sizeDelta = new Vector2(artWidth, artHeight);
            rectTransform.anchoredPosition = new Vector2((width - artWidth) / 2f, -top);
            // S0017_03：龙湘从右侧原地淡入一秒，后续表情交给剧情对白。
            if (rainEntrance)
            {
                canvasRenderer.SetAlpha(0f);
                CrossFadeAlpha(1f, 1f, true);
            }
        }
    }
}
