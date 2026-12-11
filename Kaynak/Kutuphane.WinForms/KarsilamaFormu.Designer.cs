namespace Kutuphane.WinForms;

// Giriş formunun bileşenleri ve yerleşim ayarları. Giriş kuralları diğer partial dosyada bulunur.
partial class KarsilamaFormu
{
    private TableLayoutPanel layout = null!;
    private Panel photo = null!;
    private Panel formPanel = null!;
    private Panel card = null!;
    private Label welcome = null!;
    private Label brand = null!;
    private Label heading = null!;
    private Label intro = null!;
    private Label userLabel = null!;
    private Label passwordLabel = null!;
    private YuvarlakGirisAlani userField = null!;
    private TextBox userInput = null!;
    private YuvarlakGirisAlani passwordField = null!;
    private TextBox passwordInput = null!;
    private YuvarlakDugme submit = null!;
    private YuvarlakDugme switchMode = null!;
    private LinkLabel adminMode = null!;
    private Label status = null!;

    private void InitializeComponent()
    {
        System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(KarsilamaFormu));
        SuspendLayout();
        layout = new TableLayoutPanel();
        layout.Name = "layout";
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        photo = new Panel();
        photo.Name = "photo";
        photo.Dock = DockStyle.Fill;
        photo.Margin = Padding.Empty;
        photo.BackColor = Color.FromArgb(49, 34, 28);
        photo.BackgroundImage = (Image)resources.GetObject("photo.BackgroundImage");
        photo.BackgroundImageLayout = ImageLayout.Stretch;
        formPanel = new Panel();
        formPanel.Name = "formPanel";
        formPanel.Dock = DockStyle.Fill;
        formPanel.Margin = Padding.Empty;
        formPanel.BackColor = Color.FromArgb(249, 246, 238);
        card = new Panel();
        card.Name = "card";
        card.Size = new Size(344, 520);
        card.BackColor = Color.FromArgb(249, 246, 238);
        card.Anchor = AnchorStyles.None;
        welcome = new Label();
        welcome.Name = "welcome";
        welcome.Text = "Hendek MYO Kütüphanesine\nhoş geldiniz.";
        welcome.Dock = DockStyle.Bottom;
        welcome.Height = 168;
        welcome.Padding = new Padding(28, 0, 20, 24);
        welcome.TextAlign = ContentAlignment.MiddleLeft;
        welcome.AutoSize = false;
        welcome.ForeColor = Color.White;
        welcome.Font = new Font("Georgia", 24F, FontStyle.Regular);
        welcome.BackColor = Color.Transparent;
        brand = new Label();
        brand.Name = "brand";
        brand.Text = "HENDEK MYO KÜTÜPHANESİ";
        brand.Location = new Point(6, 9);
        brand.AutoSize = true;
        brand.ForeColor = Color.FromArgb(30, 64, 52);
        brand.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        heading = new Label();
        heading.Name = "heading";
        heading.Text = "Üye girişi";
        heading.Location = new Point(3, 46);
        heading.AutoSize = true;
        heading.ForeColor = Color.FromArgb(33, 43, 37);
        heading.Font = new Font("Georgia", 31F, FontStyle.Regular);
        intro = new Label();
        intro.Name = "intro";
        intro.Text = "Hesabınıza giriş yapın.";
        intro.Location = new Point(6, 111);
        intro.AutoSize = true;
        intro.ForeColor = Color.FromArgb(80, 92, 84);
        intro.Font = new Font("Segoe UI", 11F, FontStyle.Regular);
        userLabel = new Label();
        userLabel.Name = "userLabel";
        userLabel.Text = "Kullanıcı adı";
        userLabel.Location = new Point(6, 149);
        userLabel.AutoSize = true;
        userLabel.ForeColor = Color.FromArgb(33, 43, 37);
        userLabel.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        passwordLabel = new Label();
        passwordLabel.Name = "passwordLabel";
        passwordLabel.Text = "Parola";
        passwordLabel.Location = new Point(6, 223);
        passwordLabel.AutoSize = true;
        passwordLabel.ForeColor = Color.FromArgb(33, 43, 37);
        passwordLabel.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        userField = new YuvarlakGirisAlani();
        userField.Name = "userField";
        userField.Location = new Point(6, 176);
        userField.Size = new Size(330, 42);
        userField.TabIndex = 1;
        userInput = new TextBox();
        userInput.Name = "userInput";
        userInput.Location = new Point(12, 9);
        userInput.Size = new Size(306, 25);
        userInput.BorderStyle = BorderStyle.None;
        userInput.Font = new Font("Segoe UI", 13F);
        userInput.AccessibleName = "Kullanıcı adı";
        userInput.TabIndex = 0;
        userField.Controls.Add(userInput);
        passwordField = new YuvarlakGirisAlani();
        passwordField.Name = "passwordField";
        passwordField.Location = new Point(6, 250);
        passwordField.Size = new Size(330, 42);
        passwordField.BackColor = Color.White;
        passwordField.TabIndex = 2;
        passwordInput = new TextBox();
        passwordInput.Name = "passwordInput";
        passwordInput.Location = new Point(12, 9);
        passwordInput.Size = new Size(267, 25);
        passwordInput.BorderStyle = BorderStyle.None;
        passwordInput.Font = new Font("Segoe UI", 13F);
        passwordInput.AccessibleName = "Parola";
        passwordInput.TabIndex = 0;
        passwordInput.UseSystemPasswordChar = true;
        passwordField.Controls.Add(passwordInput);
        submit = new YuvarlakDugme();
        submit.Name = "submit";
        submit.Text = "Giriş Yap";
        submit.Location = new Point(6, 316);
        submit.Size = new Size(330, 45);
        submit.TabIndex = 4;
        submit.FlatStyle = FlatStyle.Flat;
        submit.BackColor = Color.FromArgb(30, 64, 52);
        submit.ForeColor = Color.White;
        submit.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        submit.Cursor = Cursors.Hand;
        submit.UseVisualStyleBackColor = false;
        submit.FlatAppearance.BorderColor = Color.FromArgb(30, 64, 52);
        switchMode = new YuvarlakDugme();
        switchMode.Name = "switchMode";
        switchMode.Text = "Üye Ol";
        switchMode.Location = new Point(6, 372);
        switchMode.Size = new Size(330, 45);
        switchMode.TabIndex = 5;
        switchMode.FlatStyle = FlatStyle.Flat;
        switchMode.BackColor = Color.FromArgb(54, 76, 66);
        switchMode.ForeColor = Color.White;
        switchMode.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        switchMode.Cursor = Cursors.Hand;
        switchMode.UseVisualStyleBackColor = false;
        switchMode.FlatAppearance.BorderColor = Color.FromArgb(39, 57, 48);
        switchMode.FlatAppearance.MouseOverBackColor = Color.FromArgb(67, 92, 80);
        adminMode = new LinkLabel();
        adminMode.Name = "adminMode";
        adminMode.Text = "Yönetici Girişi";
        adminMode.Location = new Point(6, 443);
        adminMode.AutoSize = true;
        adminMode.LinkColor = Color.FromArgb(30, 64, 52);
        adminMode.ActiveLinkColor = Color.FromArgb(50, 100, 78);
        adminMode.VisitedLinkColor = Color.FromArgb(30, 64, 52);
        adminMode.LinkBehavior = LinkBehavior.HoverUnderline;
        adminMode.Cursor = Cursors.Hand;
        adminMode.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        adminMode.TabIndex = 6;
        adminMode.LinkClicked += AdminMode_LinkClicked;
        status = new Label();
        status.Name = "status";
        status.Text = "";
        status.Location = new Point(6, 466);
        status.AutoSize = true;
        status.ForeColor = Color.FromArgb(80, 92, 84);
        status.Font = new Font("Segoe UI", 10F);
        status.AutoSize = false;
        status.Size = new Size(330, 42);
        status.AccessibleRole = AccessibleRole.StaticText;
        var credits = new TableLayoutPanel
        {
            Name = "credits",
            Dock = DockStyle.Bottom,
            Height = 106,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(24, 8, 18, 8),
            BackColor = Color.FromArgb(28, 45, 39)
        };
        credits.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104F));
        credits.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        credits.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        using var logoStream = new MemoryStream((byte[])resources.GetObject("SubuLogo")!);
        using var logoSource = Image.FromStream(logoStream);
        var logoImage = new Bitmap(logoSource);
        var logo = new PictureBox
        {
            Name = "subuLogo",
            AccessibleName = "Sakarya Uygulamalı Bilimler Üniversitesi logosu",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 0),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = logoImage
        };
        logo.Disposed += (_, _) => logoImage.Dispose();

        var author = new Label
        {
            Name = "author",
            Text = "Hazırlayan: Ensar GENÇ\nSakarya Uygulamalı Bilimler Üniversitesi\nHendek Meslek Yüksekokulu\nRobotik ve Yapay Zeka",
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft
        };
        credits.Controls.Add(logo, 0, 0);
        credits.Controls.Add(author, 1, 0);
        photo.Controls.Add(welcome);
        photo.Controls.Add(credits);
        layout.Controls.Add(photo, 0, 0);
        layout.Controls.Add(formPanel, 1, 0);
        formPanel.Controls.Add(card);
        card.Controls.AddRange(new Control[] { brand, heading, intro, userLabel, passwordLabel, userField, passwordField, submit, switchMode, adminMode, status });
        card.Location = new Point(85, 74);
        formPanel.Resize += CenterCard;
        submit.Click += Submit_Click;
        switchMode.Click += SwitchMode_Click;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        AcceptButton = submit;
        BackColor = Color.FromArgb(249, 246, 238);
        ClientSize = new Size(1120, 660);
        MinimumSize = new Size(920, 580);
        Controls.Add(layout);
        Name = "KarsilamaFormu";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Hendek MYO Kütüphanesi";
        ResumeLayout(false);
    }
}
