// by Ptijoy
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[StructLayout(LayoutKind.Sequential)]
struct WaveFormat
{
    public ushort tag, channels;
    public uint rate, bytesPerSec;
    public ushort blockAlign, bits, extra;
}

[StructLayout(LayoutKind.Sequential)]
struct WaveHdr
{
    public IntPtr data;
    public uint length, recorded;
    public IntPtr user;
    public uint flags, loops;
    public IntPtr next, reserved;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
struct DeviceCaps
{
    public ushort mid, pid;
    public uint version;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
    public uint formats;
    public ushort channels, reserved;
    public uint support; // utilisé seulement pour les sorties
}

static class Native
{
    [DllImport("winmm.dll")] public static extern int waveInGetNumDevs();
    [DllImport("winmm.dll")] public static extern int waveOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] public static extern int waveInGetDevCapsW(IntPtr id, out DeviceCaps caps, int size);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] public static extern int waveOutGetDevCapsW(IntPtr id, out DeviceCaps caps, int size);
    [DllImport("winmm.dll")] public static extern int waveInOpen(out IntPtr h, int id, ref WaveFormat f, IntPtr evt, IntPtr inst, int flags);
    [DllImport("winmm.dll")] public static extern int waveOutOpen(out IntPtr h, int id, ref WaveFormat f, IntPtr evt, IntPtr inst, int flags);
    [DllImport("winmm.dll")] public static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] public static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] public static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] public static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] public static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] public static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] public static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] public static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] public static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] public static extern int waveInClose(IntPtr h);
    [DllImport("winmm.dll")] public static extern int waveOutClose(IntPtr h);
}

class Sortie
{
    IntPtr appareil;
    readonly IntPtr[] tampons = new IntPtr[Moteur.Buffers];

    public void Ouvrir(int id, ref WaveFormat f)
    {
        Moteur.Verifier(Native.waveOutOpen(out appareil, id, ref f, IntPtr.Zero, IntPtr.Zero, 0), "Impossible d'ouvrir la sortie");
        for (int i = 0; i < tampons.Length; i++)
        {
            tampons[i] = Moteur.Creer();
            Moteur.Verifier(Native.waveOutPrepareHeader(appareil, tampons[i], Moteur.HdrSize), "Préparation de la sortie");
        }
    }

    public void Envoyer(short[] son, short[] travail, int n, int volume)
    {
        if (appareil == IntPtr.Zero) return;
        // S'il n'y a pas de tampon libre, on saute ce bloc pour éviter le retard.
        foreach (IntPtr s in tampons)
        {
            if ((Moteur.Flags(s) & Moteur.InQueue) != 0) continue;
            for (int i = 0; i < n; i++) travail[i] = (short)(son[i] * volume / 100);
            var o = (WaveHdr)Marshal.PtrToStructure(s, typeof(WaveHdr));
            Marshal.Copy(travail, 0, o.data, n);
            Marshal.WriteInt32(s, IntPtr.Size, n * 2); // dwBufferLength
            Native.waveOutWrite(appareil, s, Moteur.HdrSize);
            break;
        }
    }

    public void Fermer()
    {
        if (appareil == IntPtr.Zero) return;
        Native.waveOutReset(appareil);
        for (int i = 0; i < tampons.Length; i++)
        {
            if (tampons[i] == IntPtr.Zero) continue;
            Native.waveOutUnprepareHeader(appareil, tampons[i], Moteur.HdrSize);
            Moteur.Detruire(tampons[i]);
            tampons[i] = IntPtr.Zero;
        }
        Native.waveOutClose(appareil);
        appareil = IntPtr.Zero;
    }
}

// Lit le micro, amplifie jusqu'à écrêter, et renvoie le son vers la sortie.
class Moteur
{
    public const int Buffers = 4; const int Samples = 960; // 20 ms à 48 kHz
    const uint Done = 1; public const uint InQueue = 16;
    public static readonly int HdrSize = Marshal.SizeOf(typeof(WaveHdr));
    static readonly int FlagsOffset = (int)Marshal.OffsetOf(typeof(WaveHdr), "flags");

    public volatile int Force = 25, Volume = 20, VolumeRetour = 20, Niveau = 0;
    public volatile bool Extreme = false;
    IntPtr micro;
    readonly Sortie principale = new Sortie(), retour = new Sortie();
    readonly IntPtr[] entrees = new IntPtr[Buffers];
    readonly AutoResetEvent signal = new AutoResetEvent(false);
    Thread fil;
    volatile bool actif;

    public static void Verifier(int code, string quoi)
    {
        if (code != 0) throw new Exception(quoi + " (erreur audio " + code + ")");
    }

    public static IntPtr Creer()
    {
        var h = new WaveHdr { data = Marshal.AllocHGlobal(Samples * 2), length = Samples * 2 };
        IntPtr p = Marshal.AllocHGlobal(HdrSize);
        Marshal.StructureToPtr(h, p, false);
        return p;
    }

    public static uint Flags(IntPtr hdr) { return (uint)Marshal.ReadInt32(hdr, FlagsOffset); }

    public void Demarrer(int idEntree, int idSortie, int? idRetour)
    {
        var f = new WaveFormat { tag = 1, channels = 1, rate = 48000, bytesPerSec = 96000, blockAlign = 2, bits = 16 };
        try
        {
            Verifier(Native.waveInOpen(out micro, idEntree, ref f, signal.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000), "Impossible d'ouvrir le micro");
            principale.Ouvrir(idSortie, ref f);
            if (idRetour.HasValue) retour.Ouvrir(idRetour.Value, ref f);
            for (int i = 0; i < Buffers; i++)
            {
                entrees[i] = Creer();
                Verifier(Native.waveInPrepareHeader(micro, entrees[i], HdrSize), "Préparation du micro");
                Verifier(Native.waveInAddBuffer(micro, entrees[i], HdrSize), "Tampon du micro");
            }
            actif = true;
            fil = new Thread(Boucle) { IsBackground = true, Priority = ThreadPriority.Highest };
            fil.Start();
            Verifier(Native.waveInStart(micro), "Démarrage du micro");
        }
        catch { Arreter(); throw; }
    }

    void Boucle()
    {
        var son = new short[Samples];
        var travail = new short[Samples];
        int suivant = 0;
        float grave = 0;
        int garde = 0;
        while (actif)
        {
            signal.WaitOne(100);
            while (actif && (Flags(entrees[suivant]) & Done) != 0)
            {
                var h = (WaveHdr)Marshal.PtrToStructure(entrees[suivant], typeof(WaveHdr));
                int n = (int)h.recorded / 2;
                Marshal.Copy(h.data, son, 0, n);
                int force = Force, max = 0;
                for (int i = 0; i < n; i++)
                {
                    float x = son[i];
                    bool extreme = Extreme;
                    if (extreme) { grave += 0.03f * (x - grave); x += 6 * grave; } // gonfle les graves
                    int v = (int)Math.Max(-32767f, Math.Min(32767f, x * force));
                    // Son "cassé" : un échantillon sur 6, sur très peu de niveaux.
                    if (extreme) { if (i % 6 == 0) garde = v / 8192 * 8192; v = garde; }
                    max = Math.Max(max, Math.Abs(v));
                    son[i] = (short)v;
                }
                Niveau = max * 100 / 32767;
                principale.Envoyer(son, travail, n, Volume);
                retour.Envoyer(son, travail, n, VolumeRetour);
                Native.waveInAddBuffer(micro, entrees[suivant], HdrSize);
                suivant = (suivant + 1) % Buffers;
            }
        }
    }

    public void Arreter()
    {
        actif = false;
        if (fil != null) { signal.Set(); fil.Join(); fil = null; }
        if (micro != IntPtr.Zero) Native.waveInReset(micro);
        principale.Fermer();
        retour.Fermer();
        for (int i = 0; i < Buffers; i++)
        {
            if (entrees[i] == IntPtr.Zero) continue;
            Native.waveInUnprepareHeader(micro, entrees[i], HdrSize);
            Detruire(entrees[i]);
            entrees[i] = IntPtr.Zero;
        }
        if (micro != IntPtr.Zero) Native.waveInClose(micro);
        micro = IntPtr.Zero;
        Niveau = 0;
    }

    public static void Detruire(IntPtr p)
    {
        Marshal.FreeHGlobal(((WaveHdr)Marshal.PtrToStructure(p, typeof(WaveHdr))).data);
        Marshal.FreeHGlobal(p);
    }
}

static class Theme
{
    public static readonly Color Fond = Color.FromArgb(17, 17, 23), Carte = Color.FromArgb(28, 28, 38),
        Champ = Color.FromArgb(42, 42, 55), Texte = Color.FromArgb(240, 240, 245), Gris = Color.FromArgb(150, 150, 170),
        Rouge = Color.FromArgb(255, 61, 87), Orange = Color.FromArgb(255, 153, 51), Vert = Color.FromArgb(52, 211, 153);

    public static GraphicsPath Arrondi(RectangleF r, float rayon)
    {
        float d = Math.Max(1, Math.Min(rayon * 2, Math.Min(r.Width, r.Height)));
        var c = new GraphicsPath();
        c.AddArc(r.X, r.Y, d, d, 180, 90);
        c.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        c.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        c.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        c.CloseFigure();
        return c;
    }

    public static void Remplir(Graphics g, RectangleF r, float rayon, Color c)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        using (var chemin = Arrondi(r, rayon))
        using (var pinceau = new SolidBrush(c)) g.FillPath(pinceau, chemin);
    }
}

// Base des commandes dessinées à la main.
class Dessin : Control
{
    public Dessin()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
}

class Carte : Panel
{
    public Carte() { DoubleBuffered = true; BackColor = Theme.Fond; ResizeRedraw = true; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Remplir(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), Width / 28f, Theme.Carte);
    }
}

class Curseur : Dessin
{
    public int Minimum, Maximum = 100;
    int valeur;
    public event EventHandler ValueChanged;

    public int Value
    {
        get { return valeur; }
        set
        {
            int v = Math.Max(Minimum, Math.Min(Maximum, value));
            if (v == valeur) return;
            valeur = v;
            Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }

    public Curseur() { SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; BackColor = Theme.Carte; }

    void Placer(int x)
    {
        float marge = Height / 2f;
        Value = (int)Math.Round(Minimum + (x - marge) / (Width - 2 * marge) * (Maximum - Minimum));
    }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) Placer(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Placer(e.X); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Value--;
        if (e.KeyCode == Keys.Right) Value++;
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float marge = Height / 2f, piste = Height / 4f, largeur = Width - 2 * marge;
        float x = marge + largeur * (valeur - Minimum) / (Maximum - Minimum);
        Theme.Remplir(g, new RectangleF(marge, marge - piste / 2, largeur, piste), piste / 2, Theme.Champ);
        using (var degrade = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Theme.Orange, Theme.Rouge, 0f))
        using (var chemin = Theme.Arrondi(new RectangleF(marge, marge - piste / 2, Math.Max(piste, x - marge), piste), piste / 2))
            g.FillPath(degrade, chemin);
        float rayon = Height * (Focused ? 0.42f : 0.34f);
        g.FillEllipse(Brushes.White, x - rayon, marge - rayon, rayon * 2, rayon * 2);
    }
}

class Interrupteur : CheckBox
{
    public Interrupteur()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Carte;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float h = Height * 0.75f, l = h * 1.8f, y = (Height - h) / 2;
        Theme.Remplir(g, new RectangleF(0, y, l, h), h / 2, Checked ? Theme.Rouge : Theme.Champ);
        float d = h * 0.72f, m = (h - d) / 2;
        g.FillEllipse(Brushes.White, Checked ? l - d - m : m, y + m, d, d);
        var zone = new Rectangle((int)(l + h / 2), 0, Width - (int)(l + h / 2), Height);
        TextRenderer.DrawText(g, Text, Font, zone, Theme.Texte, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, zone, Theme.Gris, BackColor);
    }
}

class Vumetre : Dessin
{
    int valeur;
    public int Value { get { return valeur; } set { if (value != valeur) { valeur = value; Invalidate(); } } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const int n = 40;
        float pas = (float)Width / n;
        for (int i = 0; i < n; i++)
        {
            Color c = i < n * 0.6 ? Theme.Vert : i < n * 0.85 ? Theme.Orange : Theme.Rouge;
            if (i * 100 >= valeur * n) c = Theme.Champ;
            Theme.Remplir(g, new RectangleF(i * pas, 0, pas * 0.7f, Height - 1), pas * 0.2f, c);
        }
    }
}

class Fenetre : Form
{
    readonly Moteur moteur = new Moteur();
    readonly ComboBox entree = new ComboBox(), sortie = new ComboBox(), casque = new ComboBox();
    readonly Curseur force = new Curseur(), volume = new Curseur(), volumeRetour = new Curseur();
    readonly Label texteForce, texteVolume, texteRetour;
    readonly Interrupteur retourActif = new Interrupteur(), extremeActif = new Interrupteur();
    readonly Button bouton = new Button();
    readonly Vumetre niveau = new Vumetre();
    readonly System.Windows.Forms.Timer minuterie = new System.Windows.Forms.Timer();
    bool enMarche;

    static void Placer(Control parent, Control c, int x, int y, int l, int h)
    {
        c.SetBounds(x, y, l, h);
        parent.Controls.Add(c);
    }

    static Label Texte(Control parent, string texte, int x, int y, int l, int h, float taille, Color couleur, FontStyle style)
    {
        var t = new Label { Text = texte, ForeColor = couleur, BackColor = parent is Carte ? Theme.Carte : Theme.Fond,
                            Font = new Font("Segoe UI", taille, style) };
        Placer(parent, t, x, y, l, h);
        return t;
    }

    static void Liste(Control parent, ComboBox c, int y)
    {
        c.DropDownStyle = ComboBoxStyle.DropDownList;
        c.FlatStyle = FlatStyle.Flat;
        c.BackColor = Theme.Champ;
        c.ForeColor = Theme.Texte;
        c.DrawMode = DrawMode.OwnerDrawFixed;
        c.DrawItem += delegate(object o, DrawItemEventArgs e)
        {
            bool choisi = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(choisi ? Theme.Rouge : Theme.Champ)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
                TextRenderer.DrawText(e.Graphics, c.Items[e.Index].ToString(), c.Font, e.Bounds, Theme.Texte,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        Placer(parent, c, 18, y, 328, 28);
    }

    Fenetre()
    {
        SuspendLayout();
        Text = "Micro saturé";
        Font = new Font("Segoe UI", 10);
        BackColor = Theme.Fond;
        ForeColor = Theme.Texte;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(768, 500);

        Texte(this, "MICRO SATURÉ", 18, 10, 500, 40, 20, Theme.Rouge, FontStyle.Bold);
        Texte(this, "Mets un casque avant de démarrer, sinon ça siffle (larsen).", 21, 52, 700, 22, 9.5f, Theme.Gris, FontStyle.Regular);

        var appareils = new Carte();
        Placer(this, appareils, 16, 84, 364, 312);
        Texte(appareils, "APPAREILS", 18, 14, 200, 20, 9, Theme.Gris, FontStyle.Bold);
        Texte(appareils, "Micro", 18, 44, 328, 20, 10, Theme.Texte, FontStyle.Regular);
        Liste(appareils, entree, 66);
        Texte(appareils, "Sortie (« CABLE Input » pour le jeu)", 18, 108, 328, 20, 10, Theme.Texte, FontStyle.Regular);
        Liste(appareils, sortie, 130);
        retourActif.Text = "Retour son (m'entendre)";
        Placer(appareils, retourActif, 18, 180, 328, 28);
        Liste(appareils, casque, 216);
        texteRetour = Texte(appareils, "", 18, 252, 328, 20, 10, Theme.Texte, FontStyle.Regular);
        Placer(appareils, volumeRetour, 12, 274, 340, 26);

        var son = new Carte();
        Placer(this, son, 388, 84, 364, 312);
        Texte(son, "SON", 18, 14, 200, 20, 9, Theme.Gris, FontStyle.Bold);
        Texte(son, "Saturation", 18, 56, 150, 22, 11, Theme.Texte, FontStyle.Regular);
        texteForce = Texte(son, "", 176, 36, 170, 52, 26, Theme.Orange, FontStyle.Bold);
        texteForce.TextAlign = ContentAlignment.MiddleRight;
        Placer(son, force, 12, 100, 340, 30);
        extremeActif.Text = "Mode EXTRÊME (graves + son cassé)";
        Placer(son, extremeActif, 18, 160, 328, 28);
        texteVolume = Texte(son, "", 18, 234, 328, 20, 10, Theme.Texte, FontStyle.Regular);
        Placer(son, volume, 12, 260, 340, 30);

        Placer(this, niveau, 18, 410, 732, 16);
        bouton.FlatStyle = FlatStyle.Flat;
        bouton.FlatAppearance.BorderSize = 0;
        bouton.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        bouton.ForeColor = Color.White;
        bouton.Cursor = Cursors.Hand;
        Placer(this, bouton, 16, 438, 736, 46);

        entree.Items.Add("Par défaut");
        for (int i = 0; i < Native.waveInGetNumDevs(); i++)
        {
            DeviceCaps c;
            Native.waveInGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(DeviceCaps)) - 4);
            entree.Items.Add(c.name ?? "Micro " + (i + 1));
        }
        sortie.Items.Add("Par défaut");
        for (int i = 0; i < Native.waveOutGetNumDevs(); i++)
        {
            DeviceCaps c;
            Native.waveOutGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(DeviceCaps)));
            sortie.Items.Add(c.name ?? "Sortie " + (i + 1));
        }
        foreach (object nom in sortie.Items) casque.Items.Add(nom);
        entree.SelectedIndex = sortie.SelectedIndex = casque.SelectedIndex = 0;

        force.Minimum = 1; force.Maximum = 500; force.Value = 25;
        volume.Maximum = volumeRetour.Maximum = 80; volume.Value = volumeRetour.Value = 20;
        casque.Enabled = volumeRetour.Enabled = false;

        force.ValueChanged += delegate { Reglages(); };
        volume.ValueChanged += delegate { Reglages(); };
        volumeRetour.ValueChanged += delegate { Reglages(); };
        entree.SelectedIndexChanged += delegate { Relancer(); };
        sortie.SelectedIndexChanged += delegate { Relancer(); };
        casque.SelectedIndexChanged += delegate { if (retourActif.Checked) Relancer(); };
        retourActif.CheckedChanged += delegate { casque.Enabled = volumeRetour.Enabled = retourActif.Checked; Relancer(); };
        extremeActif.CheckedChanged += delegate { moteur.Extreme = extremeActif.Checked; };
        bouton.Click += delegate { if (enMarche) Arreter(); else Demarrer(); };
        minuterie.Interval = 50;
        minuterie.Tick += delegate { niveau.Value = Math.Min(100, moteur.Niveau); };
        FormClosing += delegate { Arreter(); };
        Reglages();
        Arreter();
        ResumeLayout(false);
        PerformLayout();
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribut, ref int valeur, int taille);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int sombre = 1;
        DwmSetWindowAttribute(Handle, 20, ref sombre, 4); // barre de titre sombre
    }

    void Reglages()
    {
        moteur.Force = force.Value;
        moteur.Volume = volume.Value;
        moteur.VolumeRetour = volumeRetour.Value;
        texteRetour.Text = "Volume du retour : " + volumeRetour.Value + " %";
        texteForce.Text = "×" + force.Value;
        texteVolume.Text = "Volume de sortie : " + volume.Value + " %";
    }

    void Demarrer()
    {
        try
        {
            moteur.Demarrer(entree.SelectedIndex - 1, sortie.SelectedIndex - 1,
                retourActif.Checked ? casque.SelectedIndex - 1 : (int?)null); // -1 = par défaut
            enMarche = true;
            bouton.Text = "■  ARRÊTER";
            bouton.BackColor = Theme.Champ;
            minuterie.Start();
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, Text); }
    }

    void Arreter()
    {
        moteur.Arreter();
        enMarche = false;
        minuterie.Stop();
        niveau.Value = 0;
        bouton.Text = "▶  DÉMARRER";
        bouton.BackColor = Theme.Rouge;
    }

    void Relancer()
    {
        if (enMarche) { Arreter(); Demarrer(); }
    }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.Run(new Fenetre());
    }
}
