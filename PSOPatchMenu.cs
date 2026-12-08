using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class MenuKeys
{
    private static readonly HashSet<string> Hashes = ReadHashes();

    internal static bool Valid(string entry)
    {
        string key = entry.Trim().Replace("-", "").ToUpperInvariant();
        if (!Regex.IsMatch(key, @"\A[A-HJ-NP-Z2-9]{16}\z")) return false;
        using (var sha = SHA256.Create())
            return Hashes.Contains(BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(key))).Replace("-", ""));
    }

    private static HashSet<string> ReadHashes()
    {
        using (Stream file = Assembly.GetExecutingAssembly().GetManifestResourceStream("PSO.MenuKeyHashes"))
        using (var reader = new StreamReader(file))
            return new HashSet<string>(reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
    }
}

internal sealed class PatchMenu : Form
{
    private static readonly Color Background = Color.FromArgb(9, 10, 11);
    private static readonly Color Surface = Color.FromArgb(20, 22, 23);
    private static readonly Color Outline = Color.FromArgb(51, 78, 79);
    private static readonly Color TextColor = Color.FromArgb(234, 247, 244);
    private static readonly Color Muted = Color.FromArgb(168, 193, 190);
    private static readonly Color Accent = Color.FromArgb(113, 238, 186);
    private static readonly Color Error = Color.FromArgb(255, 166, 154);
    private readonly Panel body;
    private Label notice;
    private bool unlocked;
    private bool working;
    private HashSet<Option> selected = new HashSet<Option>();
    private readonly string profilePath;
    private static readonly Image Logo = LoadLogo();

    internal PatchMenu() : this(SavedSelection.ProfilePath) { }

    internal PatchMenu(string profilePath)
    {
        this.profilePath = profilePath;
        Text = "Pro Soccer Online | Otimização";
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(720, 615);
        BackColor = Background;
        ForeColor = TextColor;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        var hero = new Panel { Dock = DockStyle.Top, Height = 128 };
        hero.Paint += PaintHero;
        TextAt(hero, "PRO SOCCER ONLINE", 38, 28, 300, 24, 10F, FontStyle.Bold, Accent);
        TextAt(hero, "Central de otimização", 37, 57, 505, 53, 27F, FontStyle.Bold, TextColor);
        body = new Panel { Dock = DockStyle.Fill, BackColor = Background };
        Controls.Add(body);
        Controls.Add(hero);
        ShowGate();
    }

    private static void PaintHero(object sender, PaintEventArgs e)
    {
        var panel = (Panel)sender;
        if (panel.ClientRectangle.IsEmpty) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new LinearGradientBrush(panel.ClientRectangle, Color.FromArgb(24, 30, 28),
                                                Color.FromArgb(10, 12, 13), 20F))
            e.Graphics.FillRectangle(bg, panel.ClientRectangle);
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        int width = Math.Min(156, Logo.Width * 80 / Logo.Height);
        int height = Logo.Height * width / Logo.Width;
        e.Graphics.DrawImage(Logo, panel.Width - width - 42, (panel.Height - height) / 2, width, height);
        using (var pen = new Pen(Outline)) e.Graphics.DrawLine(pen, 0, panel.Height - 1, panel.Width, panel.Height - 1);
    }

    private static Image LoadLogo()
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PSO.Logo"))
        using (Image bitmap = Image.FromStream(stream)) return new Bitmap(bitmap);
    }

    private void ClearBody()
    {
        AcceptButton = null;
        while (body.Controls.Count > 0) body.Controls[0].Dispose();
    }

    private void ShowGate()
    {
        unlocked = false;
        ClearBody();
        TextAt(body, "Desbloquear menu", 38, 28, 560, 38, 19F, FontStyle.Bold, TextColor);
        TextAt(body, "Digite ou cole uma das chaves de acesso.", 39, 70, 560, 28, 11F, FontStyle.Regular, Muted);
        TextAt(body, "Chave de acesso", 39, 119, 300, 22, 10F, FontStyle.Bold, TextColor);

        var key = new TextBox { AccessibleName = "Chave de acesso", MaxLength = 28, UseSystemPasswordChar = true,
            Location = new Point(39, 147), Width = 370, BackColor = Surface, ForeColor = TextColor,
            Font = new Font("Consolas", 15F), BorderStyle = BorderStyle.FixedSingle };
        body.Controls.Add(key);
        var show = new CheckBox { Text = "Mostrar", AutoSize = true, Location = new Point(425, 153), ForeColor = Muted };
        show.CheckedChanged += delegate { key.UseSystemPasswordChar = !show.Checked; };
        body.Controls.Add(show);
        var button = ButtonAt(body, "Entrar com a chave  →", 39, 209, 370, true);
        notice = TextAt(body, "", 39, 271, 575, 52, 10F, FontStyle.Regular, Error);
        button.Click += delegate
        {
            if (MenuKeys.Valid(key.Text))
            {
                unlocked = true;
                try
                {
                    Option[] saved = SavedSelection.Load(profilePath);
                    selected = new HashSet<Option>(saved ?? Launcher.CurrentOptions());
                    ShowDashboard();
                    if (saved != null) notice.Text = "Configurações salvas carregadas.";
                }
                catch (Exception error)
                {
                    selected.Clear();
                    ShowDashboard();
                    notice.ForeColor = Error;
                    notice.Text = error.Message;
                }
            }
            else { notice.Text = "Chave inválida. Confira os caracteres e tente de novo."; key.SelectAll(); key.Focus(); }
        };
        AcceptButton = button;
        ActiveControl = key;
    }

    private void ShowDashboard()
    {
        if (!unlocked) return;
        ClearBody();
        TextAt(body, "O que você quer ajustar?", 38, 19, 500, 39, 19F, FontStyle.Bold, TextColor);
        string state;
        try { state = Launcher.Status(); }
        catch (Exception error) { state = error.Message; }
        TextAt(body, state, 40, 57, 575, 23, 10F, FontStyle.Bold, Accent);
        var pane = new Panel { Location = new Point(39, 135), Size = new Size(642, 240), BackColor = Surface, AutoScroll = true };
        body.Controls.Add(pane);
        string[] groups = { "Desempenho", "GPU", "Estádio", "Texturas", "Personalizar" };
        int[] widths = {119, 62, 83, 89, 122};
        int x = 39;
        var tabs = new List<Button>();
        for (int i = 0; i < groups.Length; ++i)
        {
            string group = groups[i];
            Button tab = ButtonAt(body, group, x, 85, widths[i], false);
            x += widths[i] + 6;
            tabs.Add(tab);
            tab.ForeColor = i == 0 ? Accent : TextColor;
            tab.Click += delegate
            {
                foreach (Button other in tabs) other.ForeColor = other == tab ? Accent : TextColor;
                ShowOptions(pane, group);
            };
        }
        ButtonAt(body, "Bloquear", 545, 85, 136, false).Click += delegate { ShowGate(); };
        ShowOptions(pane, groups[0]);
        ButtonAt(body, "Aplicar e jogar", 39, 388, 194, true).Click += async delegate { await Change(true, true); };
        ButtonAt(body, "Salvar configurações", 248, 388, 214, false).Click += delegate { SaveOptions(); };
        ButtonAt(body, "Modo normal", 477, 388, 204, false).Click += delegate { ShowDisable(); };
        notice = TextAt(body, "Feche o jogo antes de aplicar. Os ajustes de GPU e entrada valem ao iniciar por aqui.", 39, 442, 642, 38, 10F, FontStyle.Regular, Muted);
    }

    private void SaveOptions()
    {
        if (!unlocked || working) return;
        try
        {
            SavedSelection.Save(profilePath, selected.ToArray());
            notice.ForeColor = Accent;
            notice.Text = "Configurações salvas. Use Aplicar e jogar para ativar a seleção.";
        }
        catch (Exception error)
        {
            notice.ForeColor = Error;
            notice.Text = error.Message;
        }
    }

    private void ShowOptions(Panel pane, string group)
    {
        while (pane.Controls.Count > 0) pane.Controls[0].Dispose();
        pane.AutoScrollPosition = Point.Empty;
        int y = 10;
        if (group == "Desempenho") {
            var network = ButtonAt(pane,"Comparar ping e perda por região",20,y,350,false);
            network.Click += async delegate {
                network.Enabled=false;
                try {
                    string report=await Task.Run((Func<string>)ImageImport.RegionReport);
                    MessageBox.Show(this,report,"Rede · regiões do PSO");
                } catch(Exception error) { notice.Text=error.Message; }
                finally { if(!network.IsDisposed) network.Enabled=true; }
            };
            y+=45;
        }
        if (group == "Personalizar")
        {
            TextAt(pane, "Céu personalizado", 20, y + 3, 185, 28, 10F, FontStyle.Bold, TextColor);
            ButtonAt(pane, "Trocar e aplicar imagem…", 215, y - 4, 270, true).Click += async delegate {
                using (var dialog = new OpenFileDialog { Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.webp", Title = "Imagem do céu" })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    body.Enabled = false;
                    try
                    {
                        var sky = Option.All.Single(o => o.Pack == "pakchunk601-Imagem_P");
                        notice.Text = "Preparando a imagem do céu…";
                        await Task.Run(delegate { ImageImport.ConvertImage(sky.Pack, dialog.FileName); });
                        selected.RemoveWhere(o => o.Slot == sky.Slot);
                        selected.Add(sky);
                        SavedSelection.Save(profilePath, selected.ToArray());
                        body.Enabled = true;
                        await Change(true, false);
                    }
                    catch (Exception error) { notice.Text = error.Message; }
                    finally { body.Enabled = true; }
                }
            };
            y += 44;
            TextAt(pane, "Câmera do jogador", 20, y + 3, 185, 28, 10F, FontStyle.Bold, TextColor);
            var look = ButtonAt(pane, "Ctrl+P · olhar ao redor", 215, y - 4, 270, false);
            look.Click += delegate {
                try { notice.Text = LookShortcut.Toggle(); }
                catch (Exception error) { notice.Text = error.Message; }
            };
            y += 44;
            foreach (string slot in Option.All.Where(o => o.Group == group).Select(o => o.Slot).Distinct())
            {
                var variants = Option.All.Where(o => o.Slot == slot).ToArray();
                TextAt(pane, slot, 20, y + 3, 185, 28, 10F, FontStyle.Bold, TextColor);
                var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
                    Location = new Point(215, y), Width = 270, AccessibleName = slot };
                combo.Items.Add("Original do jogo");
                foreach (Option variant in variants) combo.Items.Add(variant.Label);
                combo.SelectedIndex = Array.FindIndex(variants, o => selected.Contains(o)) + 1;
                combo.SelectedIndexChanged += delegate {
                    if (combo.SelectedIndex > 0 && ImageImport.IsImage(variants[combo.SelectedIndex - 1].Pack)
                        && !File.Exists(ImageImport.Bundle(variants[combo.SelectedIndex - 1].Pack))) {
                        combo.SelectedIndex = Array.FindIndex(variants, o => selected.Contains(o)) + 1;
                        notice.Text = "Use Imagem… para escolher um arquivo primeiro.";
                        return;
                    }
                    selected.ExceptWith(variants);
                    if (combo.SelectedIndex > 0) selected.Add(variants[combo.SelectedIndex - 1]);
                };
                pane.Controls.Add(combo);
                var imageOption = variants.FirstOrDefault(o => ImageImport.IsImage(o.Pack));
                if (imageOption != null && slot != "Céu") {
                    bool pitch = imageOption.Pack == "pakchunk611-Imagem_P";
                    var import = ButtonAt(pane, pitch ? "Escolher cor" : "Imagem…", 492, y - 4, 104, false);
                    import.Click += async delegate {
                        string input;
                        if (pitch) {
                            using (var picker = new ColorDialog { Color = Color.Black, FullOpen = true }) {
                                if (picker.ShowDialog(this) != DialogResult.OK) return;
                                input = String.Format("#{0:X2}{1:X2}{2:X2}", picker.Color.R, picker.Color.G, picker.Color.B);
                            }
                        } else {
                            using (var dialog = new OpenFileDialog { Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.webp", Title = slot }) {
                                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                                input = dialog.FileName;
                            }
                        }
                            body.Enabled = false;
                            notice.Text = "Preparando " + slot + "…";
                            try {
                                await Task.Run(delegate { ImageImport.ConvertImage(imageOption.Pack, input); });
                                combo.SelectedIndex = Array.IndexOf(variants, imageOption) + 1;
                                notice.Text = pitch ? input + " pronto. Use Aplicar e jogar." : "Imagem pronta. Use Aplicar e jogar.";
                            } catch (Exception error) { notice.Text = error.Message; }
                            finally { body.Enabled = true; }
                    };
                }
                y += 40;
            }
            return;
        }
        foreach (Option option in Option.All.Where(item => item.Group == group))
        {
            var toggle = new CheckBox { Checked = selected.Contains(option), Text = option.Label, ForeColor = TextColor,
                Location = new Point(20, y), Size = new Size(590, 33), Font = Font };
            toggle.CheckedChanged += delegate {
                if (toggle.Checked) {
                    if (option.Slot != null) selected.RemoveWhere(o => o.Slot == option.Slot);
                    selected.Add(option);
                } else selected.Remove(option);
            };
            pane.Controls.Add(toggle);
            y += 39;
        }
    }

    private void ShowDisable()
    {
        if (!unlocked) return;
        ClearBody();
        TextAt(body, "Voltar ao modo normal", 38, 27, 570, 40, 19F, FontStyle.Bold, TextColor);
        TextAt(body, "Desativa todas as opções, restaura os ajustes salvos e guarda os arquivos removidos em um backup.",
            39, 80, 572, 56, 11F, FontStyle.Regular, Muted);
        ButtonAt(body, "Desativar e jogar", 39, 153, 222, true).Click += async delegate { await Change(false, true); };
        ButtonAt(body, "Só desativar", 275, 153, 174, false).Click += async delegate { await Change(false, false); };
        ButtonAt(body, "Voltar", 463, 153, 155, false).Click += delegate { ShowDashboard(); };
        notice = TextAt(body, "Feche o jogo antes de desativar.", 39, 224, 575, 72, 10F, FontStyle.Regular, Muted);
    }

    private async Task Change(bool enable, bool start)
    {
        if (!unlocked || working) return;
        working = true;
        Button[] buttons = Buttons(body);
        foreach (Button b in buttons) b.Enabled = false;
        notice.ForeColor = Muted;
        notice.Text = "Aguarde enquanto os arquivos são conferidos…";
        try
        {
            Option[] options = enable ? selected.ToArray() : new Option[0];
            await Task.Run(delegate { Launcher.Run(options, start); });
            if (enable) SavedSelection.Save(profilePath, options);
            ShowDashboard();
            notice.ForeColor = Accent;
            notice.Text = enable ? (start ? "Seleção aplicada. Abrindo pela Steam…" : "Imagem do céu aplicada. Abra o jogo para conferir.") :
                start ? "Otimizações desativadas. Abrindo pela Steam…" : "Otimizações desativadas.";
        }
        catch (UnauthorizedAccessException)
        {
            notice.ForeColor = Error;
            notice.Text = "O Windows exige permissão de administrador para alterar esta pasta.";
            if (MessageBox.Show(this, "Abrir o menu como administrador? A chave será pedida de novo.", Text,
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try { if (Launcher.OpenAsAdmin()) { working = false; Close(); } }
                catch (Exception error) { notice.Text = error.Message; }
            }
        }
        catch (Exception error)
        {
            notice.ForeColor = Error;
            notice.Text = error.Message;
        }
        finally
        {
            working = false;
            foreach (Button b in buttons) if (!b.IsDisposed) b.Enabled = true;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        base.OnFormClosing(e);
    }

    private static Button[] Buttons(Control control)
    {
        var buttons = new List<Button>();
        foreach (Control child in control.Controls)
        {
            var b = child as Button;
            if (b != null) buttons.Add(b);
            else buttons.AddRange(Buttons(child));
        }
        return buttons.ToArray();
    }

    private static Label TextAt(Control parent, string text, int x, int y, int w, int h, float size, FontStyle style, Color color)
    {
        var label = new Label { Text = text, ForeColor = color, BackColor = Color.Transparent,
            Location = new Point(x, y), Size = new Size(w, h), Font = new Font("Segoe UI", size, style) };
        parent.Controls.Add(label);
        return label;
    }

    private static Button ButtonAt(Control parent, string text, int x, int y, int width, bool primary)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(width, 42),
            BackColor = primary ? Accent : Surface, ForeColor = primary ? Background : TextColor,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
        button.FlatAppearance.BorderColor = primary ? Accent : Outline;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(156, 248, 209) : Color.FromArgb(36, 59, 61);
        parent.Controls.Add(button);
        return button;
    }
}
