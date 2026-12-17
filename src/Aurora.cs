using System;
using System.Windows;
using System.Windows.Media;

// All positions are device-independent. The display receives a level, never PCM.
public sealed class Aurora : FrameworkElement
{
    public double Phase, Level;
    public bool Active;
    static Color Hex(string value) { return (Color)ColorConverter.ConvertFromString(value); }
    static readonly LinearGradientBrush Spectrum = MakeSpectrum();

    static LinearGradientBrush MakeSpectrum()
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0,.5), EndPoint = new Point(1,.5) };
        string[] colors = { "#002ACDFD","#6994FF","#41EAFF","#AD9BFF","#F99BFF","#C450FF","#007C47FE" };
        for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(Hex(colors[i]),i/6.0));
        b.Freeze();
        return b;
    }

    static void Halo(DrawingContext dc, double x, double y, double w, double h, Color color)
    {
        var fill = new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B));
        dc.DrawEllipse(fill,null,new Point(x,y),w,h);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth, height = ActualHeight;
        if (width < 20 || height < 20) return;
        dc.PushTransform(new TranslateTransform(width/2,height/2));
        double size = height/250;
        dc.PushTransform(new ScaleTransform(size,size));
        double span = Math.Min(790, width/(2*size));
        double volume = Math.Min(1, Level);
        Halo(dc, -88, 1, span*.82, 124, Color.FromArgb(42,43,92,240));
        Halo(dc, 92,-2, span*.81, 124, Color.FromArgb(44,172,35,245));

        for (int band=0; band<2; band++)
        {
            dc.PushOpacity(band == 0 ? .43 : .26);
            var pen = new Pen(Spectrum, .75);
            for (int i=0; i<36; i++)
            {
                var ribbon = new StreamGeometry();
                using (var line = ribbon.Open())
                {
                    for (int j=0; j<=170; j++)
                    {
                        double t = (j-85)/85.0, x = span*t, f = i/35.0;
                        double env = Math.Pow(1-t*t,2);
                        double a = 13*t+Phase*.75+band*3.3+f*1.9;
                        double y = env*((36+volume*24)*Math.Sin(a)+19*Math.Cos(22*t-f*3+Phase)+30*(f-.5));
                        if (j==0) line.BeginFigure(new Point(x,y),false,false);
                        else line.LineTo(new Point(x,y),true,true);
                    }
                }
                ribbon.Freeze();
                dc.DrawGeometry(null,pen,ribbon);
            }
            dc.Pop();
        }

        double zoom = 1+volume*.09;
        dc.PushTransform(new ScaleTransform(zoom,zoom));
        Halo(dc,0,0,126,122,Color.FromArgb(210,85,66,250));
        Halo(dc,-36,-4,81,102,Color.FromArgb(199,32,191,254));
        Halo(dc,38,8,81,100,Color.FromArgb(215,212,58,229));
        var ring = new LinearGradientBrush(Hex("#63F7FF"),Hex("#FF74DA"),24);
        ring.GradientStops.Add(new GradientStop(Hex("#8587FF"),.35));
        ring.GradientStops.Add(new GradientStop(Hex("#EDD1FF"),.69));
        for (int band=0; band<3; band++)
        {
            for (int i=0; i<24; i++)
            {
                double f = i/23.0;
                var path = new StreamGeometry();
                using (var line = path.Open())
                {
                    for (int j=0; j<144; j++)
                    {
                        double a = j*Math.PI/72;
                        double k = Phase*(band==1 ? -1 : 1)+band*2.094;
                        double r = 69+f*16+9*Math.Sin(3*a+k+1.8*f)+4*Math.Cos(5*a-2*f-k);
                        Point p = new Point(r*Math.Cos(a),r*Math.Sin(a));
                        if (j==0) line.BeginFigure(p,false,true);
                        else line.LineTo(p,true,true);
                    }
                }
                path.Freeze();
                dc.PushOpacity(.16 + .7*f*f*f);
                dc.DrawGeometry(null,new Pen(ring,i==23 ? 1.35 : .83),path);
                dc.Pop();
            }
        }
        if (Active) dc.DrawEllipse(null,new Pen(Brushes.White,1),new Point(),99+volume*4,99+volume*4);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }
}
