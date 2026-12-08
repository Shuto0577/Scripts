using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 1戦の後に、選んだ場面の前後の録画を見せて「焦っていた／焦っていなかった／覚えていない」を答えてもらい、
    /// 最後に「一番焦った場面」を選んでもらう画面（<see cref="PanicFightReview"/> が付けて使う）。
    ///
    /// 人は戦闘中の経過時間を覚えていないので、場面は時刻ではなく、前後の映像で示す。
    /// 何を測っているかを伝えないよう、場面の説明の文は付けない。
    /// 録画の無い場面は、その瞬間の画面1枚（無ければ灰色）で見せる。
    /// 表示中はゲームを止め、マウスのカーソルを出す。Esc で残りを答えずに閉じられる。
    /// 画面は実行中に作り、シーンにもプレハブにも保存しない。
    /// </summary>
    public sealed class PanicReviewPanel : MonoBehaviour
    {
        /// <summary>答えの種類。ファイルにもこの文字で書く。</summary>
        public const string AnswerPanicked = "焦っていた";
        public const string AnswerNotPanicked = "焦っていなかった";
        public const string AnswerDontRemember = "覚えていない";
        public const string AnswerSkipped = "未回答";

        /// <summary>「一番焦った場面」で、見せた場面から選ばなかった時の答え。</summary>
        public const string BestNotListed = "この中にはない";
        public const string BestNone = "焦った場面はなかった";

        // 振り返りは他のどの表示よりも手前に出す（記録中の表示は 200）
        private const int SortingOrder = 300;

        // 「ありがとうございました」を出してから閉じるまでの時間（秒）
        private const float ThanksSeconds = 1.2f;

        // 録画のコマを見せる時間の下限・上限（秒）。間が空いたコマ（交戦の切れ目など）で止まって見えないように
        private const float MinFrameSeconds = 0.05f;
        private const float MaxFrameSeconds = 0.3f;

        // 繰り返しの前に、最後のコマで止める時間（秒）
        private const float LoopPauseSeconds = 0.6f;

        // 「一番焦った場面」で並べる画像の大きさ
        private static readonly Vector2 ChoiceImageSize = new Vector2(280f, 158f);

        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.95f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.22f, 0.26f, 1f);
        private static readonly Color TextColor = new Color(0.95f, 0.95f, 0.95f, 1f);
        private static readonly Color TimelineColor = new Color(0.4f, 0.4f, 0.45f, 1f);
        private static readonly Color MarkerColor = new Color(0.95f, 0.25f, 0.2f, 1f);
        private static readonly Color MissingImageColor = new Color(0.15f, 0.15f, 0.15f, 1f);

        private IReadOnlyList<PanicMoment> _moments;
        private Func<PanicMoment, List<PanicRecordedFrame>> _getClip;
        private Action<PanicMoment, string> _onAnswered;
        private Action<PanicMoment, string> _onBestChosen;
        private Action _onFinished;
        private int _current;
        private Phase _phase;
        private float _thanksRemaining;

        private readonly List<Texture2D> _clipTextures = new List<Texture2D>();
        private readonly List<float> _clipTimes = new List<float>();
        private readonly List<Texture2D> _choiceTextures = new List<Texture2D>();
        private int _clipFrame;
        private float _clipFrameRemaining;

        private GameObject _canvasObject;
        private RawImage _image;
        private RectTransform _timeline;
        private RectTransform _playhead;
        private RectTransform _momentMarker;
        private TextMeshProUGUI _progressText;
        private TextMeshProUGUI _questionText;
        private GameObject _answerArea;
        private GameObject _choiceArea;
        private GameObject _skipButton;

        private float _savedTimeScale;
        private CursorLockMode _savedLockState;
        private bool _savedCursorVisible;

        private enum Phase
        {
            Question,
            ChooseBest,
            Thanks,
        }

        /// <summary>
        /// 振り返りを始める。場面に答えるたびに onAnswered、一番焦った場面を選ぶと onBestChosen
        /// （見せた場面から選ばなかった時は moment が null）、閉じると onFinished を呼ぶ。
        /// getClip は場面の前後の録画のコマを返す（無ければ空）。
        /// </summary>
        public void Open(
            IReadOnlyList<PanicMoment> moments,
            Func<PanicMoment, List<PanicRecordedFrame>> getClip,
            Action<PanicMoment, string> onAnswered,
            Action<PanicMoment, string> onBestChosen,
            Action onFinished
        )
        {
            _moments = moments;
            _getClip = getClip;
            _onAnswered = onAnswered;
            _onBestChosen = onBestChosen;
            _onFinished = onFinished;
            _current = 0;
            _phase = Phase.Question;

            // 振り返りの間はゲームを止め、ボタンを押せるようカーソルを出す
            _savedTimeScale = Time.timeScale;
            _savedLockState = Cursor.lockState;
            _savedCursorVisible = Cursor.visible;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            BuildCanvas();
            ShowCurrent();
        }

        private void Update()
        {
            if (_canvasObject == null)
                return;

            switch (_phase)
            {
                case Phase.Question:
                    AdvanceClip(Time.unscaledDeltaTime);
                    HandleQuestionKeys();
                    break;
                case Phase.ChooseBest:
                    HandleChoiceKeys();
                    break;
                case Phase.Thanks:
                    _thanksRemaining -= Time.unscaledDeltaTime;
                    if (_thanksRemaining < 0f)
                        Close();
                    break;
            }
        }

        private void OnDestroy()
        {
            ReleaseTextures(_clipTextures);
            ReleaseTextures(_choiceTextures);
        }

        private void HandleQuestionKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                Answer(AnswerPanicked);
            else if (
                keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame
            )
                Answer(AnswerNotPanicked);
            else if (
                keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame
            )
                Answer(AnswerDontRemember);
            else if (keyboard.escapeKey.wasPressedThisFrame)
                SkipRemaining();
        }

        private void HandleChoiceKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                ChooseBest(null, AnswerSkipped);
                return;
            }
            for (int i = 0; i < _moments.Count && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    ChooseBest(_moments[i], null);
                    return;
                }
            }
        }

        private void Answer(string answer)
        {
            if (_phase != Phase.Question || _current >= _moments.Count)
                return;

            _onAnswered?.Invoke(_moments[_current], answer);
            _current++;
            if (_current < _moments.Count)
                ShowCurrent();
            else
                ShowChoices();
        }

        // 残りを答えずに閉じる（答えなかった場面は「未回答」として残す）
        private void SkipRemaining()
        {
            if (_phase == Phase.Thanks)
                return;

            for (; _current < _moments.Count; _current++)
            {
                _onAnswered?.Invoke(_moments[_current], AnswerSkipped);
            }
            _onBestChosen?.Invoke(null, AnswerSkipped);
            ShowThanks();
        }

        /// <param name="moment">選んだ場面。見せた場面から選ばなかった時は null で、answer にその答えを渡す。</param>
        private void ChooseBest(PanicMoment moment, string answer)
        {
            if (_phase != Phase.ChooseBest)
                return;

            _onBestChosen?.Invoke(moment, answer);
            ShowThanks();
        }

        // ─── 場面ごとの質問 ───

        private void ShowCurrent()
        {
            PanicMoment moment = _moments[_current];
            LoadClip(moment);
            _progressText.SetText("全{0}場面のうち {1} つ目", _moments.Count, _current + 1);
            _questionText.text =
                "この場面で、あなたは焦っていましたか？\n"
                + "<size=70%>赤い印のところがその瞬間です。映像はくり返し流れます</size>";
        }

        private void LoadClip(PanicMoment moment)
        {
            ReleaseTextures(_clipTextures);
            _clipTimes.Clear();

            foreach (PanicRecordedFrame frame in _getClip(moment))
            {
                Texture2D texture = LoadImage(frame.Path);
                if (texture == null)
                    continue;
                _clipTextures.Add(texture);
                _clipTimes.Add(frame.Time);
            }

            bool hasClip = _clipTextures.Count > 0;
            _timeline.gameObject.SetActive(hasClip);
            if (hasClip)
            {
                float start = _clipTimes[0];
                float length = Mathf.Max(_clipTimes[^1] - start, 0.01f);
                SetTimelinePosition(_momentMarker, (moment.Time - start) / length);
                ShowClipFrame(0);
                return;
            }

            _image.texture = moment.Still;
            _image.color = moment.Still != null ? Color.white : MissingImageColor;
        }

        private void AdvanceClip(float deltaTime)
        {
            if (_clipTextures.Count == 0)
                return;

            _clipFrameRemaining -= deltaTime;
            if (_clipFrameRemaining > 0f)
                return;

            int next = _clipFrame + 1 < _clipTextures.Count ? _clipFrame + 1 : 0;
            ShowClipFrame(next);
        }

        private void ShowClipFrame(int index)
        {
            _clipFrame = index;
            _image.texture = _clipTextures[index];
            _image.color = Color.white;

            bool isLast = index == _clipTextures.Count - 1;
            _clipFrameRemaining = isLast
                ? LoopPauseSeconds
                : Mathf.Clamp(
                    _clipTimes[index + 1] - _clipTimes[index],
                    MinFrameSeconds,
                    MaxFrameSeconds
                );

            float start = _clipTimes[0];
            float length = Mathf.Max(_clipTimes[^1] - start, 0.01f);
            SetTimelinePosition(_playhead, (_clipTimes[index] - start) / length);
        }

        private void SetTimelinePosition(RectTransform mark, float ratio)
        {
            float x = (Mathf.Clamp01(ratio) - 0.5f) * _timeline.sizeDelta.x;
            mark.anchoredPosition = new Vector2(x, 0f);
        }

        // ─── 一番焦った場面 ───

        private void ShowChoices()
        {
            ReleaseTextures(_clipTextures);
            _phase = Phase.ChooseBest;
            _answerArea.SetActive(false);
            _image.gameObject.SetActive(false);
            _timeline.gameObject.SetActive(false);
            _progressText.text = "最後の質問";
            _questionText.text =
                "今の戦闘で、一番焦ったのはどの場面ですか？\n"
                + "<size=70%>画像を押すか、番号のキーで選んでください</size>";
            _questionText.rectTransform.anchoredPosition = new Vector2(0f, 250f);

            _choiceArea.SetActive(true);
            float totalWidth = _moments.Count * (ChoiceImageSize.x + 20f) - 20f;
            for (int i = 0; i < _moments.Count; i++)
            {
                PanicMoment moment = _moments[i];
                float x =
                    -totalWidth * 0.5f + ChoiceImageSize.x * 0.5f + i * (ChoiceImageSize.x + 20f);
                CreateChoice(i + 1, moment, new Vector2(x, 20f));
            }

            CreateButton(
                _choiceArea.transform,
                BestNotListed,
                new Vector2(-260f, -260f),
                () => ChooseBest(null, BestNotListed)
            );
            CreateButton(
                _choiceArea.transform,
                BestNone,
                new Vector2(260f, -260f),
                () => ChooseBest(null, BestNone)
            );
        }

        private void CreateChoice(int number, PanicMoment moment, Vector2 position)
        {
            Image frame = CreateImage(_choiceArea.transform, $"Choice{number}", ButtonColor);
            frame.rectTransform.anchoredPosition = position;
            frame.rectTransform.sizeDelta = ChoiceImageSize + new Vector2(12f, 56f);
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.onClick.AddListener(() => ChooseBest(moment, null));

            var imageObject = new GameObject("Image", typeof(RectTransform));
            imageObject.transform.SetParent(frame.transform, false);
            var image = imageObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            image.rectTransform.sizeDelta = ChoiceImageSize;
            Texture2D texture = LoadMomentImage(moment);
            image.texture = texture;
            image.color = texture != null ? Color.white : MissingImageColor;

            CreateText(
                frame.transform,
                "Number",
                number.ToString(),
                30f,
                new Vector2(0f, -ChoiceImageSize.y * 0.5f - 6f),
                new Vector2(ChoiceImageSize.x, 40f)
            );
        }

        // 場面の瞬間に一番近いコマを1枚読む（録画が無ければ、その瞬間の画面）
        private Texture2D LoadMomentImage(PanicMoment moment)
        {
            List<PanicRecordedFrame> clip = _getClip(moment);
            if (clip.Count == 0)
                return moment.Still;

            PanicRecordedFrame nearest = clip[0];
            foreach (PanicRecordedFrame frame in clip)
            {
                if (Mathf.Abs(frame.Time - moment.Time) < Mathf.Abs(nearest.Time - moment.Time))
                    nearest = frame;
            }
            Texture2D texture = LoadImage(nearest.Path);
            if (texture != null)
                _choiceTextures.Add(texture);
            return texture;
        }

        private void ShowThanks()
        {
            _phase = Phase.Thanks;
            _answerArea.SetActive(false);
            _choiceArea.SetActive(false);
            _skipButton.SetActive(false);
            _image.gameObject.SetActive(false);
            _timeline.gameObject.SetActive(false);
            _progressText.text = string.Empty;
            _questionText.text = "ありがとうございました。";
            _questionText.rectTransform.anchoredPosition = Vector2.zero;
            _thanksRemaining = ThanksSeconds;
        }

        private void Close()
        {
            Destroy(_canvasObject);
            _canvasObject = null;
            ReleaseTextures(_clipTextures);
            ReleaseTextures(_choiceTextures);

            Time.timeScale = _savedTimeScale;
            AudioListener.pause = false;
            Cursor.lockState = _savedLockState;
            Cursor.visible = _savedCursorVisible;

            _onFinished?.Invoke();
        }

        // 書き出しは別スレッドなので、まだ書かれていないコマは飛ばす
        private static Texture2D LoadImage(string path)
        {
            if (!File.Exists(path))
                return null;

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (texture.LoadImage(bytes))
                return texture;
            Destroy(texture);
            return null;
        }

        private static void ReleaseTextures(List<Texture2D> textures)
        {
            foreach (Texture2D texture in textures)
            {
                if (texture != null)
                    Destroy(texture);
            }
            textures.Clear();
        }

        // ─── 画面の組み立て（1920×1080 を基準に、画面の大きさに合わせて拡大縮小する） ───

        private void BuildCanvas()
        {
            _canvasObject = new GameObject("PanicReviewCanvas");
            _canvasObject.hideFlags = HideFlags.DontSave;
            _canvasObject.transform.SetParent(transform, false);

            var canvas = _canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = _canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _canvasObject.AddComponent<GraphicRaycaster>();

            Image background = CreateImage(_canvasObject.transform, "Background", PanelColor);
            Stretch(background.rectTransform);

            CreateText(
                _canvasObject.transform,
                "Title",
                "今の戦闘について教えてください",
                40f,
                new Vector2(0f, 470f),
                new Vector2(1700f, 70f)
            );
            _progressText = CreateText(
                _canvasObject.transform,
                "Progress",
                string.Empty,
                26f,
                new Vector2(0f, 415f),
                new Vector2(1200f, 40f)
            );

            var imageObject = new GameObject("Clip", typeof(RectTransform));
            imageObject.transform.SetParent(_canvasObject.transform, false);
            _image = imageObject.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _image.rectTransform.anchoredPosition = new Vector2(0f, 90f);
            _image.rectTransform.sizeDelta = new Vector2(960f, 540f);

            BuildTimeline();

            _questionText = CreateText(
                _canvasObject.transform,
                "Question",
                string.Empty,
                32f,
                new Vector2(0f, -275f),
                new Vector2(1700f, 110f)
            );

            _answerArea = new GameObject("Answers", typeof(RectTransform));
            _answerArea.transform.SetParent(_canvasObject.transform, false);
            CreateButton(
                _answerArea.transform,
                "1  焦っていた",
                new Vector2(-460f, -400f),
                () => Answer(AnswerPanicked)
            );
            CreateButton(
                _answerArea.transform,
                "2  焦っていなかった",
                new Vector2(0f, -400f),
                () => Answer(AnswerNotPanicked)
            );
            CreateButton(
                _answerArea.transform,
                "3  覚えていない",
                new Vector2(460f, -400f),
                () => Answer(AnswerDontRemember)
            );
            _skipButton = CreateButton(
                _canvasObject.transform,
                "答えずに閉じる（Esc）",
                new Vector2(740f, -490f),
                SkipRemaining,
                new Vector2(360f, 56f),
                22f
            );

            _choiceArea = new GameObject("Choices", typeof(RectTransform));
            _choiceArea.transform.SetParent(_canvasObject.transform, false);
            _choiceArea.SetActive(false);
        }

        // 映像の下の線。赤い印が場面の瞬間、白い印が今見えているコマ
        private void BuildTimeline()
        {
            Image line = CreateImage(_canvasObject.transform, "Timeline", TimelineColor);
            _timeline = line.rectTransform;
            _timeline.anchoredPosition = new Vector2(0f, -195f);
            _timeline.sizeDelta = new Vector2(960f, 8f);

            _momentMarker = CreateImage(_timeline, "MomentMarker", MarkerColor).rectTransform;
            _momentMarker.sizeDelta = new Vector2(10f, 36f);

            _playhead = CreateImage(_timeline, "Playhead", TextColor).rectTransform;
            _playhead.sizeDelta = new Vector2(6f, 24f);
        }

        private static Image CreateImage(Transform parent, string objectName, Color color)
        {
            var imageObject = new GameObject(objectName, typeof(RectTransform));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string objectName,
            string content,
            float fontSize,
            Vector2 position,
            Vector2 size
        )
        {
            var textObject = new GameObject(objectName, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            // 既定フォント（TMP Settings）は日本語を含む NotoSansJP なので、フォントは指定しない
            text.text = content;
            text.fontSize = fontSize;
            text.color = TextColor;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = size;
            return text;
        }

        private static GameObject CreateButton(
            Transform parent,
            string label,
            Vector2 position,
            UnityEngine.Events.UnityAction onClick,
            Vector2? size = null,
            float fontSize = 30f
        )
        {
            Image image = CreateImage(parent, label, ButtonColor);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size ?? new Vector2(420f, 80f);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            TextMeshProUGUI text = CreateText(
                image.transform,
                "Label",
                label,
                fontSize,
                Vector2.zero,
                image.rectTransform.sizeDelta
            );
            Stretch(text.rectTransform);
            return image.gameObject;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
