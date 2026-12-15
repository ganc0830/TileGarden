using System.Globalization;
using System.Windows;
using System.Windows.Media;
namespace TileGarden;
public sealed class TileFace:FrameworkElement
{
    public int Face {get;init;}
    static readonly Brush Blue=new SolidColorBrush(Color.FromRgb(0,113,227));
    static readonly Brush Gray=new SolidColorBrush(Color.FromRgb(110,110,115));
    static readonly int[][] Spots=[[4],[0,8],[0,4,8],[0,2,6,8],[0,2,4,6,8],[0,2,3,5,6,8],[0,2,3,4,5,6,8],[0,1,2,3,5,6,7,8],[0,1,2,3,4,5,6,7,8]];
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);int number=Face%9+1;
        void Text(string value,double size,double x,double y,Brush brush){var text=new FormattedText(value,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,new Typeface("Microsoft YaHei"),size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);dc.DrawText(text,new Point(x,y));}
        Text(number.ToString(),11,7,4,Gray);Text(Face<9?"筒":Face<18?"条":"万",11,43,61,Gray);
        if(Face>=18){Text("一二三四五六七八九"[number-1].ToString(),26,18,14,Blue);Text("万",20,21,40,Blue);return;}
        foreach(int p in Spots[number-1]){double x=18+(p%3)*14,y=27+(p/3)*14;if(Face<9)dc.DrawEllipse(null,new Pen(Blue,2),new Point(x,y),4.2,4.2);else{var pen=new Pen(Blue,3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};dc.DrawLine(pen,new Point(x,y-4),new Point(x,y+4));dc.DrawLine(new Pen(Brushes.White,1),new Point(x-2,y),new Point(x+2,y));}}
    }
}
