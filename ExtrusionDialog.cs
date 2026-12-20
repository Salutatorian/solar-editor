using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SolarEditor;

partial class Studio
{
    void EditExtrusion(Extrusion? initial,float singleLength,float? rowLength,Extrusion? joined,Action<Extrusion?,bool> apply)
    {
        const double foot=.3048;
        var dialog=new Window{Owner=this,Title="Rail extrusion",ShowInTaskbar=false,Width=416,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height*.94,
            Background=White,FontFamily=FontFamily,FontSize=13,UseLayoutRounding=true};
        var page=new StackPanel{Margin=new(16,13,16,12)};
        dialog.Content=new ScrollViewer{Content=page,Background=White,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var units=Choice(["Metres (m)","Feet (ft)"],0);
        var title=new DockPanel();DockIn(title,units,Dock.Right);title.Children.Add(Text("Rail extrusion",16,true));
        page.Children.Add(title);
        var span=new CheckBox{Content="Span aligned racks",Margin=new(1,8,0,6)};
        if(rowLength.HasValue)page.Children.Add(span);
        int[] modes=[initial==null?0:initial.Length==0?1:2,joined==null?1:2];
        var mode=Choice(["Default  ·  Original attachment","One piece  ·  Automatic length","Custom length"],modes[0]);
        page.Children.Add(mode);

        // Drafts stay in metres. Switching units or span never re-parses a rounded display value.
        double[][] drafts=[
            [initial is {Length:>0}?initial.Length:singleLength,initial?.Stock??0,initial?.Offset??0,0,0],
            [joined?.Length??rowLength??singleLength,joined?.Stock??0,joined?.Offset??0,0,0]];
        TextBox[] boxes=[Input(""),Input(""),Input(""),Input(""),Input("")];
        string[] labels=["Length","Stock length","Offset (+ right)","Trim left","Trim right"];
        int target=0;
        bool syncing=false;
        double Factor()=>units.SelectedIndex==1?foot:1;
        double Fit()=>target==1?rowLength!.Value:singleLength;
        string Format(double m)=>(m/Factor()).ToString("0.######");
        Extrusion? result=null;
        var preview=new Canvas{Height=66,Background=Paper,ClipToBounds=true};
        var summary=Text("",13,true);summary.Margin=new(0,7,0,2);summary.TextWrapping=TextWrapping.Wrap;
        var detail=Text("",12,false,Muted);detail.TextWrapping=TextWrapping.Wrap;
        var ok=Btn("Apply",()=>dialog.DialogResult=true,true);ok.IsDefault=true;ok.MinWidth=87;
        void Presets(int i)
        {
            void Set(int feet)
            {
                if(i==0)modes[target]=2;
                else if(modes[target]==0)modes[target]=1;
                drafts[target][i]=feet*foot;
                Sync();
            }
            var row=new DockPanel{Margin=new(0,4,0,0)};
            var name=Text(labels[i]);name.Width=108;DockIn(row,name,Dock.Left);
            DockIn(row,Horizontal(Btn("6 ft",()=>Set(6)),Btn("7 ft",()=>Set(7))),Dock.Right);
            row.Children.Add(boxes[i]);page.Children.Add(row);
        }
        Presets(0);Presets(1);
        page.Children.Add(Text("Use 0 for a continuous rail without stock joints.",12,false,Muted));
        var cuts=new UniformGrid{Rows=1,Columns=3,Margin=new(0,10,0,8)};
        for(int i=2;i<boxes.Length;i++)
        {
            var field=new StackPanel{Margin=new(0,0,i==4?0:6,0)};
            field.Children.Add(Text(labels[i],12));field.Children.Add(boxes[i]);cuts.Children.Add(field);
        }
        page.Children.Add(cuts);
        page.Children.Add(preview);page.Children.Add(summary);page.Children.Add(detail);
        var cancel=Btn("Cancel",dialog.Close);cancel.IsCancel=true;
        var buttons=Horizontal(cancel,ok);buttons.Margin=new(0,9,0,0);
        buttons.HorizontalAlignment=HorizontalAlignment.Right;page.Children.Add(buttons);

        void Sync()
        {
            syncing=true;
            mode.SelectedIndex=modes[target];
            for(int i=0;i<boxes.Length;i++)
            {
                bool enabled=mode.SelectedIndex!=0 && (i!=0 || mode.SelectedIndex==2);
                double v=enabled?drafts[target][i]:i==0?Fit():0;
                boxes[i].IsEnabled=enabled;
                boxes[i].Text=double.IsFinite(v)?Format(v):"";
            }
            syncing=false;
            Preview();
        }
        void Preview()
        {
            preview.Children.Clear();
            ok.IsEnabled=false;
            result=null;
            bool original=modes[target]==0;
            double[] d=original ? [Fit(),0,0,0,0] : drafts[target];
            double raw=modes[target]==2?d[0]:Fit(), stock=d[1], left=d[3], right=d[4];
            double length=raw-left-right, offset=d[2]+(left-right)/2;
            string unit=units.SelectedIndex==1?"ft":"m";
            string Dim(double m)=>$"{Format(m)} {unit}";
            void Invalid(string reason){summary.Text="Check dimensions";detail.Text=reason;}
            if(!double.IsFinite(length+offset+stock)){Invalid("Enter a number in each active field.");return;}
            if(left<0 || right<0){Invalid("Trim amounts must be zero or greater.");return;}
            if(!original && (float)length is <.05f or >500)
                {Invalid($"After trimming, length must be {Dim(.05)} to {Dim(500)}.");return;}
            if(stock!=0 && (float)stock is <.05f or >500)
                {Invalid($"Stock must be 0 or between {Dim(.05)} and {Dim(500)}.");return;}
            if(Math.Abs((float)offset)>250){Invalid($"Final offset must be within ±{Dim(250)}.");return;}
            if(!original)result=new Extrusion(modes[target]==1 && left+right==0?0:(float)length,(float)offset,(float)stock);
            ok.IsEnabled=true;
            int pieces=stock>0?result!.Pieces(0,(float)length).Count():1;
            summary.Text=original?"Original attachment":$"{Dim(length)}   ·   {pieces} {(pieces==1?"piece":"pieces")}   ·   Offset {Dim(offset)}";
            detail.Text=$"{(target==1?"Row":"Rack")} fit {Dim(Fit())}"+
                (pieces>1?$"    ·    Last piece {Dim(length-(pieces-1)*stock)}":"");
            if(preview.ActualWidth<=24)return;
            double a=offset-length/2,b=offset+length/2;
            double min=Math.Min(-Fit()/2,a-left),max=Math.Max(Fit()/2,b+right);
            double scale=(preview.ActualWidth-24)/(max-min);
            double X(double x)=>12+(x-min)*scale;
            void Bar(double x,double y,double w,double h,Brush fill)
            {
                var r=new Rectangle{Width=Math.Max(1,w),Height=h,Fill=fill};
                Canvas.SetLeft(r,x);Canvas.SetTop(r,y);preview.Children.Add(r);
            }
            Bar(X(-Fit()/2),13,Fit()*scale,2,Muted);
            foreach(double x in new[]{-Fit()/2,Fit()/2})Bar(X(x),9,1,10,Muted);
            Bar(X(0),7,1,51,Rule);
            Bar(X(a-left),30,raw*scale,16,Rule);
            Bar(X(a),30,length*scale,16,Accent);
            // Coalesce subpixel seams on very long runs.
            int step=pieces>1?(int)Math.Clamp(Math.Ceiling(2/(stock*scale)),1,pieces):1;
            for(int k=step;k<pieces;k+=step)Bar(X(a+k*stock)-.5,30,1,16,White);
            Bar(X(offset),46,1,8,Ink);
        }
        for(int i=0;i<boxes.Length;i++)
        {
            int index=i;
            System.Windows.Automation.AutomationProperties.SetName(boxes[i],labels[i]);
            boxes[i].TextChanged+=(_,_)=>{
                if(syncing)return;
                drafts[target][index]=double.TryParse(boxes[index].Text.Replace(',','.'),NumberStyles.Float,
                    CultureInfo.InvariantCulture,out double n)?n*Factor():double.NaN;
                Preview();
            };
        }
        mode.SelectionChanged+=(_,_)=>{if(!syncing){modes[target]=mode.SelectedIndex;Sync();}};
        units.SelectionChanged+=(_,_)=>Sync();
        span.Checked+=(_,_)=>{target=1;Sync();};
        span.Unchecked+=(_,_)=>{target=0;Sync();};
        preview.SizeChanged+=(_,_)=>Preview();
        if(joined!=null)span.IsChecked=true;
        Sync();
        if(dialog.ShowDialog()==true)apply(result,target==1);
    }
}
