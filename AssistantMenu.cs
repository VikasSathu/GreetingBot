using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public sealed class AssistantMenuRenderer : ToolStripProfessionalRenderer
{
    private static readonly Color Panel = Color.FromArgb(17, 25, 43);
    private static readonly Color Edge = Color.FromArgb(47, 68, 96);
    private static readonly Color Accent = Color.FromArgb(91, 220, 255);
    private static readonly Color Text = Color.FromArgb(229, 238, 250);
    public AssistantMenuRenderer() : base(new AssistantColors()) { RoundedEdges = false; }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    { using (SolidBrush b = new SolidBrush(Panel)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        Rectangle r = e.ToolStrip.ClientRectangle;
        if (r.Width < 2 || r.Height < 2) return;
        using (Pen p = new Pen(Edge)) e.Graphics.DrawRectangle(p, 0, 0, r.Width - 1, r.Height - 1);
        using (Pen p = new Pen(Accent, 2)) e.Graphics.DrawLine(p, 8, 1, Math.Min(75, r.Width - 2), 1);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        Rectangle r = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
        if (r.Width < 2 || r.Height < 2) return;
        using (GraphicsPath path = new GraphicsPath())
        {
            int d = Math.Min(10, r.Height);
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right-d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
            path.CloseFigure();
            using (SolidBrush b = new SolidBrush(Color.FromArgb(35, 57, 82)))
                e.Graphics.FillPath(b, path);
        }
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = (e.Item.Tag as string == "accent") ? Accent :
            (e.Item.Tag as string == "status" || !e.Item.Enabled) ? Color.FromArgb(143, 166, 192) : Text;
        base.OnRenderItemText(e);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using (Pen p = new Pen(Edge)) e.Graphics.DrawLine(p, 12, y, e.Item.Width - 12, y);
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    { e.ArrowColor = Accent; base.OnRenderArrow(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Rectangle r = e.ImageRectangle;
        using (Pen p = new Pen(Accent, 2))
        {
            e.Graphics.DrawLine(p, r.Left+3, r.Top+9, r.Left+7, r.Top+13);
            e.Graphics.DrawLine(p, r.Left+7, r.Top+13, r.Left+15, r.Top+4);
        }
    }
}

public sealed class AssistantColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Color.FromArgb(17, 25, 43); } }
    public override Color ImageMarginGradientBegin { get { return Color.FromArgb(17, 25, 43); } }
    public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(17, 25, 43); } }
    public override Color ImageMarginGradientEnd { get { return Color.FromArgb(17, 25, 43); } }
}
