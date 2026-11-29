using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RacingGame
{
    public sealed class UpgradeCardWidgets
    {
        public UpgradeType Type;
        public Image CardBg;
        public Image TopAccentStrip;
        public TMP_Text TitleText;
        public TMP_Text LevelBadgeText;
        public Image LevelBadgeBg;
        public TMP_Text EffectText;
        public TMP_Text CostText;
        public Button BuyButton;
        public Image ButtonImg;
        public TMP_Text ButtonLabel;
        public readonly List<Image> LevelPips = new List<Image>(CarUpgradeSystem.MaxUpgradeLevel);
    }

    public sealed class GaragePanelWidgets
    {
        public GameObject RootPanel;
        public TMP_Text MoneyText;
        public TMP_Text BikeBrandTitleText;
        public TMP_Text BikeTaglineText;
        public Image BikePreviewImage;
        public Image BikeAccentBar;
        public TMP_Text StatsSummaryText;
        public Image SpeedBarFill;
        public Image PowerBarFill;
        public Image BrakeBarFill;
        public Image GripBarFill;
        public TMP_Text SpeedValueText;
        public TMP_Text PowerValueText;
        public TMP_Text BrakeValueText;
        public TMP_Text GripValueText;
        public TMP_Text FeedbackText;
        public Image FeedbackPanelBg;
        public readonly List<UpgradeCardWidgets> UpgradeCards = new List<UpgradeCardWidgets>(4);
    }

    /// <summary>
    /// Builder uGUI + TextMeshPro cho màn hình Xưởng nâng cấp xe.
    /// Thiết kế thoáng, ít viền chồng chéo, phân cấp thị giác rõ ràng và 100% thuần Việt.
    /// </summary>
    public static class GarageUiBuilder
    {
        public static GaragePanelWidgets BuildGaragePanel(
            Transform canvasTransform,
            UpgradeType[] upgradeTypes,
            Action onBackToLobby,
            Action onStartRace,
            Action onOpenSkinSelector,
            Action<UpgradeType> onBuyUpgrade,
            TMP_FontAsset fontOverride = null)
        {
            GameObject root = new GameObject("GaragePanel");
            root.transform.SetParent(canvasTransform, false);
            RectTransform rootRt = root.AddComponent<RectTransform>();
            LobbyUiBuilder.StretchFill(rootRt);

            Image backdrop = root.AddComponent<Image>();
            backdrop.color = new Color(0.043f, 0.059f, 0.090f, 0.98f);

            var widgets = new GaragePanelWidgets
            {
                RootPanel = root
            };

            BuildHeaderBar(root.transform, widgets, onBackToLobby, onStartRace, fontOverride);
            RectTransform safeContent = LobbyUiBuilder.CreateCenteredSafeFrame(root.transform, "GarageSafeContent", 1280f, 720f);
            BuildTelemetryColumn(safeContent, widgets, onOpenSkinSelector, fontOverride);
            BuildUpgradeDeckColumn(safeContent, widgets, upgradeTypes, onBuyUpgrade, fontOverride);

            root.SetActive(false);
            return widgets;
        }

        private static void BuildHeaderBar(
            Transform parent,
            GaragePanelWidgets widgets,
            Action onBackToLobby,
            Action onStartRace,
            TMP_FontAsset fontOverride)
        {
            Image headerBar = LobbyUiBuilder.CreateCyberPanel(
                parent, "GarageHeaderBar", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTop(headerBar.rectTransform, 0f, 1280f, 64f);
            headerBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerBar.rectTransform.sizeDelta = new Vector2(0f, 64f);

            RectTransform headerInner = LobbyUiBuilder.CreateHeaderInnerContainer(headerBar.transform, "GarageHeaderInner", 1280f, 64f);

            Button backBtn = LobbyUiBuilder.CreateCyberButton(
                headerInner, "BackBtn", "← Sảnh chính",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontBody, null, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(backBtn.GetComponent<RectTransform>(), 32f, -11f, 168f, 42f);
            backBtn.onClick.AddListener(() => onBackToLobby?.Invoke());

            TMP_Text headerTitle = LobbyUiBuilder.CreateTmpText(
                headerInner, "GarageTitle", "Xưởng nâng cấp",
                LobbyUiBuilder.FontModalTitle, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(headerTitle.rectTransform, 224f, -12f, 420f, 40f);

            Image walletPill = LobbyUiBuilder.CreateCyberPanel(
                headerInner, "GarageWalletPill", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(walletPill.rectTransform, -238f, -11f, 196f, 42f);

            widgets.MoneyText = LobbyUiBuilder.CreateWalletContent(
                walletPill, "GarageMoney", "200 xu", LobbyUiBuilder.FontBody, fontOverride);

            Button raceBtn = LobbyUiBuilder.CreateCyberButton(
                headerInner, "RaceNowBtn", "► VÀO ĐUA",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontBody, null, fontOverride);
            LobbyUiBuilder.PlaceTopRight(raceBtn.GetComponent<RectTransform>(), -32f, -11f, 190f, 42f);
            raceBtn.onClick.AddListener(() => onStartRace?.Invoke());
        }

        private static void BuildTelemetryColumn(
            Transform parent,
            GaragePanelWidgets widgets,
            Action onOpenSkinSelector,
            TMP_FontAsset fontOverride)
        {
            Image leftCol = LobbyUiBuilder.CreateCyberPanel(
                parent, "GarageTelemetryCol", LobbyUiBuilder.SurfaceLow);
            LobbyUiBuilder.PlaceTopLeft(leftCol.rectTransform, 32f, -84f, 464f, 604f);

            TMP_Text brandTitle = LobbyUiBuilder.CreateTmpText(
                leftCol.transform, "GarageBikeTitle", "Xanh Điện",
                22f, LobbyUiBuilder.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(brandTitle.rectTransform, 22f, -18f, 300f, 32f);
            widgets.BikeBrandTitleText = brandTitle;

            Button swapSkinBtn = LobbyUiBuilder.CreateCyberButton(
                leftCol.transform, "GarageSwapSkinBtn", "Đổi xe",
                LobbyUiBuilder.SurfaceHigh, LobbyUiBuilder.TextPrimary, LobbyUiBuilder.FontCaption, null, fontOverride);
            LobbyUiBuilder.PlaceTopRight(swapSkinBtn.GetComponent<RectTransform>(), -22f, -16f, 108f, 38f);
            swapSkinBtn.onClick.AddListener(() => onOpenSkinSelector?.Invoke());

            TMP_Text brandTagline = LobbyUiBuilder.CreateTmpText(
                leftCol.transform, "GarageBikeTagline", "Thuần điện xanh ngọc",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(brandTagline.rectTransform, 22f, -52f, 320f, 22f);
            widgets.BikeTaglineText = brandTagline;

            Image previewBox = LobbyUiBuilder.CreateCyberPanel(
                leftCol.transform, "GarageBikePreviewBox", LobbyUiBuilder.SurfaceLowest);
            LobbyUiBuilder.PlaceTopLeft(previewBox.rectTransform, 22f, -86f, 420f, 188f);

            GameObject previewImgObj = new GameObject("GarageBikePreviewImg");
            previewImgObj.transform.SetParent(previewBox.transform, false);
            Image previewImg = previewImgObj.AddComponent<Image>();
            previewImg.preserveAspect = true;
            previewImg.raycastTarget = false;
            LobbyUiBuilder.StretchFill(previewImg.rectTransform, 8f, 8f);
            widgets.BikePreviewImage = previewImg;

            GameObject accentObj = new GameObject("GarageBikeAccentBar");
            accentObj.transform.SetParent(previewBox.transform, false);
            Image accentBar = accentObj.AddComponent<Image>();
            accentBar.raycastTarget = false;
            accentBar.color = LobbyUiBuilder.ElectricCyan;
            LobbyUiBuilder.PlaceBottomStretch(accentBar.rectTransform, 4f);
            widgets.BikeAccentBar = accentBar;

            GameObject statsContainer = new GameObject("StatBarsContainer");
            statsContainer.transform.SetParent(leftCol.transform, false);
            RectTransform statsRt = statsContainer.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(statsRt, 22f, -290f, 420f, 250f);

            VerticalLayoutGroup vlg = statsContainer.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(0, 0, 2, 2);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            widgets.SpeedBarFill = CreateStatBarRow(
                statsContainer.transform, "MAX_SPD", "Tốc độ tối đa",
                LobbyUiBuilder.ElectricCyan, fontOverride, out TMP_Text spdVal);
            widgets.SpeedValueText = spdVal;

            widgets.PowerBarFill = CreateStatBarRow(
                statsContainer.transform, "POWER", "Công suất",
                LobbyUiBuilder.ElectricCyan, fontOverride, out TMP_Text pwrVal);
            widgets.PowerValueText = pwrVal;

            widgets.BrakeBarFill = CreateStatBarRow(
                statsContainer.transform, "BRAKE", "Lực phanh",
                LobbyUiBuilder.ElectricCyan, fontOverride, out TMP_Text brkVal);
            widgets.BrakeValueText = brkVal;

            widgets.GripBarFill = CreateStatBarRow(
                statsContainer.transform, "GRIP", "Độ bám đường",
                LobbyUiBuilder.ElectricCyan, fontOverride, out TMP_Text grpVal);
            widgets.GripValueText = grpVal;

            TMP_Text summaryTxt = LobbyUiBuilder.CreateTmpText(
                leftCol.transform, "GarageStats", "",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.Center, FontStyles.Normal, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(summaryTxt.rectTransform, 22f, -556f, 420f, 30f);
            widgets.StatsSummaryText = summaryTxt;
        }

        private static Image CreateStatBarRow(
            Transform parent,
            string key,
            string displayLabel,
            Color fillColor,
            TMP_FontAsset fontOverride,
            out TMP_Text valueText)
        {
            GameObject rowObj = new GameObject($"StatRow_{key}");
            rowObj.transform.SetParent(parent, false);
            rowObj.AddComponent<RectTransform>();

            TMP_Text lbl = LobbyUiBuilder.CreateTmpText(
                rowObj.transform, $"Lbl_{key}", displayLabel,
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, fontOverride);
            RectTransform lrt = lbl.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0.46f);
            lrt.anchorMax = new Vector2(0.62f, 1f);
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            valueText = LobbyUiBuilder.CreateTmpText(
                rowObj.transform, $"Val_{key}", "0",
                LobbyUiBuilder.FontBody, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineRight, FontStyles.Bold, fontOverride);
            RectTransform vrt = valueText.rectTransform;
            vrt.anchorMin = new Vector2(0.62f, 0.46f);
            vrt.anchorMax = new Vector2(1f, 1f);
            vrt.offsetMin = Vector2.zero;
            vrt.offsetMax = Vector2.zero;

            GameObject track = new GameObject($"Bar_{key}");
            track.transform.SetParent(rowObj.transform, false);
            Image trackImg = track.AddComponent<Image>();
            trackImg.color = LobbyUiBuilder.SurfaceContainer;
            trackImg.raycastTarget = false;
            RectTransform trt = trackImg.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.08f);
            trt.anchorMax = new Vector2(1f, 0.34f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(track.transform, false);
            Image fillImg = fill.AddComponent<Image>();
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;
            RectTransform frt = fillImg.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0.5f, 1f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            return fillImg;
        }

        private static void BuildUpgradeDeckColumn(
            Transform parent,
            GaragePanelWidgets widgets,
            UpgradeType[] upgradeTypes,
            Action<UpgradeType> onBuyUpgrade,
            TMP_FontAsset fontOverride)
        {
            GameObject rightCol = new GameObject("GarageUpgradeDeckCol");
            rightCol.transform.SetParent(parent, false);
            RectTransform rightRt = rightCol.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(rightRt, 520f, -84f, 728f, 604f);

            TMP_Text deckTitle = LobbyUiBuilder.CreateTmpText(
                rightCol.transform, "DeckTitle", "Hạng mục nâng cấp",
                LobbyUiBuilder.FontHeading, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(deckTitle.rectTransform, 4f, -4f, 280f, 34f);

            Image feedbackBg = LobbyUiBuilder.CreateCyberPanel(
                rightCol.transform, "FeedbackBanner", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(feedbackBg.rectTransform, 0f, -2f, 412f, 38f);

            TMP_Text feedbackTxt = LobbyUiBuilder.CreateTmpText(
                feedbackBg.transform, "Feedback", "",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.Center, FontStyles.Bold, fontOverride);
            LobbyUiBuilder.StretchFill(feedbackTxt.rectTransform, 12f, 2f);
            feedbackBg.gameObject.SetActive(false);

            widgets.FeedbackPanelBg = feedbackBg;
            widgets.FeedbackText = feedbackTxt;

            GameObject gridObj = new GameObject("UpgradeCardsGrid");
            gridObj.transform.SetParent(rightCol.transform, false);
            RectTransform gridRt = gridObj.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(gridRt, 0f, -52f, 728f, 552f);

            GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(354f, 266f);
            grid.spacing = new Vector2(20f, 20f);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            for (int i = 0; i < upgradeTypes.Length; i++)
            {
                UpgradeCardWidgets card = BuildUpgradeCard(
                    gridObj.transform,
                    upgradeTypes[i],
                    onBuyUpgrade,
                    fontOverride);
                widgets.UpgradeCards.Add(card);
            }
        }

        private static UpgradeCardWidgets BuildUpgradeCard(
            Transform parent,
            UpgradeType type,
            Action<UpgradeType> onBuyUpgrade,
            TMP_FontAsset fontOverride)
        {
            Image cardBg = LobbyUiBuilder.CreateCyberPanel(
                parent, $"Card_{type}", LobbyUiBuilder.SurfaceLow);

            TMP_Text cardTitle = LobbyUiBuilder.CreateTmpText(
                cardBg.transform, "CardTitle", "Nâng cấp",
                LobbyUiBuilder.FontHeading, LobbyUiBuilder.TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride, wrap: false);
            LobbyUiBuilder.PlaceTopLeft(cardTitle.rectTransform, 20f, -20f, 224f, 30f);

            Image lvBadgeBg = LobbyUiBuilder.CreateCyberPanel(
                cardBg.transform, "LevelBadge", LobbyUiBuilder.SurfaceContainer);
            LobbyUiBuilder.PlaceTopRight(lvBadgeBg.rectTransform, -20f, -20f, 84f, 30f);

            TMP_Text lvBadgeTxt = LobbyUiBuilder.CreateTmpText(
                lvBadgeBg.transform, "LevelBadgeTxt", "Cấp 0/5",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.Center, FontStyles.Bold, fontOverride);
            LobbyUiBuilder.StretchFill(lvBadgeTxt.rectTransform, 4f, 2f);

            TMP_Text cardEffect = LobbyUiBuilder.CreateTmpText(
                cardBg.transform, "CardEffect", "",
                LobbyUiBuilder.FontCaption, LobbyUiBuilder.TextMuted,
                TextAlignmentOptions.TopLeft, FontStyles.Normal, fontOverride, wrap: true);
            LobbyUiBuilder.PlaceTopLeft(cardEffect.rectTransform, 20f, -64f, 314f, 54f);

            GameObject pipsRow = new GameObject("LevelPipsRow");
            pipsRow.transform.SetParent(cardBg.transform, false);
            RectTransform pipsRt = pipsRow.AddComponent<RectTransform>();
            LobbyUiBuilder.PlaceTopLeft(pipsRt, 20f, -132f, 314f, 14f);

            HorizontalLayoutGroup hlg = pipsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            UpgradeCardWidgets cardWidgets = new UpgradeCardWidgets
            {
                Type = type,
                CardBg = cardBg,
                TitleText = cardTitle,
                LevelBadgeBg = lvBadgeBg,
                LevelBadgeText = lvBadgeTxt,
                EffectText = cardEffect
            };

            for (int p = 0; p < CarUpgradeSystem.MaxUpgradeLevel; p++)
            {
                GameObject pip = new GameObject($"Pip_{p}");
                pip.transform.SetParent(pipsRow.transform, false);
                Image pipImg = pip.AddComponent<Image>();
                pipImg.raycastTarget = false;
                pipImg.color = LobbyUiBuilder.SurfaceContainer;
                cardWidgets.LevelPips.Add(pipImg);
            }

            // Bottom purchase row: clean cost readout + primary upgrade CTA
            TMP_Text costTxt = LobbyUiBuilder.CreateTmpText(
                cardBg.transform, "CostValue", "150 xu",
                LobbyUiBuilder.FontBody, LobbyUiBuilder.SafetyAmber,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(costTxt.rectTransform, 20f, -162f, 314f, 26f);
            cardWidgets.CostText = costTxt;

            Button buyBtn = LobbyUiBuilder.CreateCyberButton(
                cardBg.transform, "BuyBtn", "Nâng cấp",
                LobbyUiBuilder.ElectricCyan, LobbyUiBuilder.OnCyan, LobbyUiBuilder.FontBody, null, fontOverride);
            LobbyUiBuilder.PlaceTopLeft(buyBtn.GetComponent<RectTransform>(), 20f, -198f, 314f, 48f);
            buyBtn.onClick.AddListener(() => onBuyUpgrade?.Invoke(type));

            cardWidgets.BuyButton = buyBtn;
            cardWidgets.ButtonImg = buyBtn.GetComponent<Image>();
            cardWidgets.ButtonLabel = LobbyUiBuilder.GetPrimaryLabel(buyBtn);
            return cardWidgets;
        }
    }
}
