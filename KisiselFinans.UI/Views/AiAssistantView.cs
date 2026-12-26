using System.Text;
using DevExpress.Utils;
using DevExpress.Utils.Html;
using DevExpress.Utils.Layout;
using DevExpress.XtraEditors;
using KisiselFinans.UI.Common;
using KisiselFinans.UI.Services;
using KisiselFinans.UI.Theme;

namespace KisiselFinans.UI.Views;

/// <summary>
/// Gemini AI destekli Finans Asistanı sohbet ekranı.
/// </summary>
public sealed class AiAssistantView : XtraUserControl, IModuleView
{
    private readonly List<ChatMessageItem> _messages = new();
    private bool _isSending;

    private HtmlContentControl _quickPromptsHtml = null!;
    private HtmlContentControl _chatHtml = null!;
    private CheckEdit _chkIncludeContext = null!;
    private TextEdit _txtInput = null!;
    private SimpleButton _btnSend = null!;

    public string ModuleTitle => "Finans Asistanı";
    public string ModuleSubtitle => "Gemini AI ile harcamalarınızı yorumlayın, bütçe ve tasarruf önerileri alın";

    public AiAssistantView()
    {
        BuildUi();
        SeedWelcomeMessage();
    }

    private void BuildUi()
    {
        SuspendLayout();

        BackColor = UiTheme.CanvasBackground;
        Padding = new Padding(22, 14, 22, 18);

        var root = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        root.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 62F)); // Header
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 10F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 44F)); // Quick prompts
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 10F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F)); // Chat area
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 12F));
        root.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 84F)); // Input bar

        var header = BuildHeaderBar();

        _quickPromptsHtml = UiTheme.CreateHtmlPanel(PromptsCss, OnQuickPromptClick);
        _quickPromptsHtml.BackColor = UiTheme.CanvasBackground;
        _quickPromptsHtml.Appearance.BackColor = UiTheme.CanvasBackground;
        _quickPromptsHtml.HtmlTemplate.Template =
            """
            <div class="pr-row">
                <div id="qp_1" class="pr-pill">Bu ayki harcamalarımı özetle</div>
                <div id="qp_2" class="pr-pill">Nereden tasarruf edebilirim?</div>
                <div id="qp_3" class="pr-pill">Bütçe aşımlarım var mı?</div>
                <div id="qp_4" class="pr-pill">Birikim hedeflerime ne kadar kaldı?</div>
            </div>
            """;

        var chatCard = UiTheme.CreateCard(new Padding(16, 14, 16, 14));
        chatCard.Dock = DockStyle.Fill;
        _chatHtml = UiTheme.CreateHtmlPanel(ChatCss);
        _chatHtml.BackColor = UiTheme.CardBackground;
        _chatHtml.Appearance.BackColor = UiTheme.CardBackground;
        chatCard.Controls.Add(_chatHtml);

        var inputCard = BuildInputBarCard();

        root.Controls.Add(header);
        root.SetCell(header, 0, 0);
        root.Controls.Add(_quickPromptsHtml);
        root.SetCell(_quickPromptsHtml, 2, 0);
        root.Controls.Add(chatCard);
        root.SetCell(chatCard, 4, 0);
        root.Controls.Add(inputCard);
        root.SetCell(inputCard, 6, 0);

        Controls.Add(root);
        ResumeLayout(false);
    }

    private TablePanel BuildHeaderBar()
    {
        var bar = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CanvasBackground
        };
        bar.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        bar.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.AutoSize, 0F));
        bar.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 32F));
        bar.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 28F));

        var lblTitle = new LabelControl
        {
            Text = ModuleTitle,
            Font = UiTheme.FontPageTitle,
            ForeColor = UiTheme.TextPrimary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };
        var lblSub = new LabelControl
        {
            Text = ModuleSubtitle,
            Font = UiTheme.FontSubtitle,
            ForeColor = UiTheme.TextSecondary,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill
        };

        var btnClear = UiTheme.CreateOutlineButton("Sohbeti Temizle", 142, 36, SvgIcons.Refresh());
        btnClear.Margin = new Padding(0, 10, 0, 0);
        btnClear.Click += (_, _) =>
        {
            _messages.Clear();
            SeedWelcomeMessage();
        };

        bar.Controls.Add(lblTitle);
        bar.SetCell(lblTitle, 0, 0);
        bar.Controls.Add(lblSub);
        bar.SetCell(lblSub, 1, 0);
        bar.Controls.Add(btnClear);
        bar.SetCell(btnClear, 0, 1);
        bar.SetRowSpan(btnClear, 2);

        return bar;
    }

    private PanelControl BuildInputBarCard()
    {
        var card = UiTheme.CreateCard(new Padding(14, 10, 14, 10));
        card.Dock = DockStyle.Fill;

        var tbl = new TablePanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.CardBackground
        };
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Relative, 100F));
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 10F));
        tbl.Columns.Add(new TablePanelColumn(TablePanelEntityStyle.Absolute, 124F));
        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Absolute, 24F));
        tbl.Rows.Add(new TablePanelRow(TablePanelEntityStyle.Relative, 100F));

        _chkIncludeContext = new CheckEdit
        {
            Text = "Kişisel finans özetimi (bakiye, gelir/gider, bütçe ve hedefler) Gemini'ye bağlam olarak paylaş",
            Checked = true,
            Dock = DockStyle.Fill,
            Font = UiTheme.FontSubtitle
        };
        _chkIncludeContext.Properties.Appearance.ForeColor = UiTheme.TextSecondary;
        _chkIncludeContext.Properties.Appearance.Options.UseForeColor = true;

        _txtInput = new TextEdit { Dock = DockStyle.Fill };
        _txtInput.Properties.NullValuePrompt = "Finans asistanına bir soru sorun... (Göndermek için Enter)";
        _txtInput.Properties.Appearance.Font = UiTheme.FontRegular;
        _txtInput.Properties.Appearance.Options.UseFont = true;
        _txtInput.Margin = new Padding(0, 4, 0, 0);
        _txtInput.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                await SendCurrentInputAsync();
            }
        };

        _btnSend = UiTheme.CreateActionButton("Gönder", UiTheme.PrimaryIndigo, 120, 36);
        _btnSend.Dock = DockStyle.Fill;
        _btnSend.Margin = new Padding(0, 4, 0, 0);
        _btnSend.Click += async (_, _) => await SendCurrentInputAsync();

        tbl.Controls.Add(_chkIncludeContext);
        tbl.SetCell(_chkIncludeContext, 0, 0);
        tbl.SetColumnSpan(_chkIncludeContext, 3);
        tbl.Controls.Add(_txtInput);
        tbl.SetCell(_txtInput, 1, 0);
        tbl.Controls.Add(_btnSend);
        tbl.SetCell(_btnSend, 1, 2);

        card.Controls.Add(tbl);
        return card;
    }

    public Task RefreshDataAsync()
    {
        RenderChat();
        return Task.CompletedTask;
    }

    private void SeedWelcomeMessage()
    {
        _messages.Add(new ChatMessageItem(
            "model",
            "Merhaba! Ben Kişisel Finans Asistanın. Yukarıdaki hazır sorulardan birine tıklayabilir veya bütçen, harcamaların, aboneliklerin ve birikim hedeflerin hakkında istediğin soruyu sorabilirsin.",
            DateTime.Now));
        RenderChat();
    }

    private async void OnQuickPromptClick(object? sender, DxHtmlElementMouseEventArgs e)
    {
        var id = UiTheme.FindClickedId(e);
        var prompt = id switch
        {
            "qp_1" => "Bu ayki harcamalarımı ve gelir-gider dengemi kısaca özetler misin?",
            "qp_2" => "Mevcut harcamalarıma ve aboneliklerime bakarak nereden tasarruf edebilirim?",
            "qp_3" => "Bütçe limitini aşan veya sınıra yaklaşan kategorilerim hangileri?",
            "qp_4" => "Birikim kumbaralarımın mevcut durumunu yorumlar mısın?",
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            await SendTextAsync(prompt);
        }
    }

    private async Task SendCurrentInputAsync()
    {
        var text = _txtInput.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text))
            return;

        _txtInput.Text = string.Empty;
        await SendTextAsync(text);
    }

    private async Task SendTextAsync(string userText)
    {
        if (_isSending)
            return;

        _isSending = true;
        _btnSend.Enabled = false;
        _txtInput.Enabled = false;

        var historySnapshot = _messages.ToList();
        _messages.Add(new ChatMessageItem("user", userText, DateTime.Now));
        RenderChat(showTyping: true);

        bool includeContext = _chkIncludeContext.Checked;

        try
        {
            var reply = await Task.Run(() =>
                GeminiChatService.SendMessageAsync(historySnapshot, userText, includeContext));

            _messages.Add(new ChatMessageItem("model", reply, DateTime.Now));
        }
        catch (Exception ex)
        {
            _messages.Add(new ChatMessageItem("error", ex.Message, DateTime.Now));
        }
        finally
        {
            _isSending = false;
            _btnSend.Enabled = true;
            _txtInput.Enabled = true;
            RenderChat(showTyping: false);
            _txtInput.Focus();
        }
    }

    private void RenderChat(bool showTyping = false)
    {
        var sb = new StringBuilder();
        sb.Append("""<div class="chat-feed">""");

        foreach (var msg in _messages)
        {
            var safeText = UiTheme.HtmlEncode(msg.Text).Replace("\r\n", "<br/>").Replace("\n", "<br/>");
            if (msg.Role == "user")
            {
                sb.Append(
                    $"""
                    <div class="msg-row row-user">
                        <div class="bubble b-user">
                            <div class="b-text-user">{safeText}</div>
                            <div class="b-time t-user">{msg.Timestamp:HH:mm}</div>
                        </div>
                    </div>
                    """);
            }
            else if (msg.Role == "error")
            {
                sb.Append(
                    $"""
                    <div class="msg-row row-ai">
                        <div class="bubble b-err">
                            <div class="b-sender s-err">Bağlantı / API Uyarısı</div>
                            <div class="b-text">{safeText}</div>
                        </div>
                    </div>
                    """);
            }
            else
            {
                sb.Append(
                    $"""
                    <div class="msg-row row-ai">
                        <div class="bubble b-ai">
                            <div class="b-sender">Gemini Finans Asistanı</div>
                            <div class="b-text">{safeText}</div>
                            <div class="b-time">{msg.Timestamp:HH:mm}</div>
                        </div>
                    </div>
                    """);
            }
        }

        if (showTyping)
        {
            sb.Append(
                """
                <div class="msg-row row-ai">
                    <div class="bubble b-ai">
                        <div class="b-sender">Gemini Finans Asistanı</div>
                        <div class="b-typing">Yanıt hazırlanıyor...</div>
                    </div>
                </div>
                """);
        }

        sb.Append("</div>");
        _chatHtml.HtmlTemplate.Template = sb.ToString();
    }

    private const string PromptsCss = """
        .pr-row {
            display: flex;
            flex-direction: row;
            flex-wrap: wrap;
            align-items: center;
            gap: 8px;
            padding-top: 4px;
        }
        .pr-pill {
            background-color: #FFFFFF;
            border: 1px solid #E6ECF5;
            border-radius: 16px;
            padding: 6px 13px;
            font-size: 8.6pt;
            font-weight: bold;
            color: #4F46E5;
            cursor: pointer;
            white-space: nowrap;
        }
        .pr-pill:hover {
            background-color: #EEF2FF;
            border-color: #4F46E5;
        }
        """;

    private const string ChatCss = """
        .chat-feed {
            display: flex;
            flex-direction: column;
            gap: 12px;
            overflow: auto;
            padding-right: 4px;
        }
        .msg-row {
            display: flex;
            flex-direction: row;
            width: 100%;
        }
        .row-user { justify-content: flex-end; }
        .row-ai { justify-content: flex-start; }
        .bubble {
            max-width: 78%;
            border-radius: 14px;
            padding: 11px 15px;
        }
        .b-user {
            background-color: #4F46E5;
            color: #FFFFFF;
        }
        .b-ai {
            background-color: #F8FAFC;
            border: 1px solid #E6ECF5;
            color: #0F172A;
        }
        .b-err {
            background-color: #FEF2F2;
            border: 1px solid #FECACA;
            color: #991B1B;
        }
        .b-sender {
            font-size: 8pt;
            font-weight: bold;
            color: #4F46E5;
            margin-bottom: 4px;
        }
        .s-err { color: #DC2626; }
        .b-text { font-size: 9.3pt; color: #0F172A; }
        .b-text-user { font-size: 9.3pt; color: #FFFFFF; }
        .b-typing { font-size: 9pt; color: #64748B; font-style: italic; }
        .b-time {
            font-size: 7.4pt;
            color: #94A3B8;
            text-align: right;
            margin-top: 4px;
        }
        .t-user { color: #C7D2FE; }
        """;
}
