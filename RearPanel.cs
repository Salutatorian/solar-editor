using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SolarEditor;
partial class Studio
{
    (Action<Module> Show,Func<RearSpec?> Read) RearFields(Action onChange)
    {
        var caption=Text("",12,false,Muted);
        caption.TextWrapping=TextWrapping.Wrap;caption.Margin=new(0,4,0,2);Add(caption);
        var body=new StackPanel();
        var drawing=new Canvas{Width=238,Height=158,Background=UiTheme.Canvas,ClipToBounds=true};
        body.Children.Add(drawing);
        var warning=Text("",12,false,Muted);warning.TextWrapping=TextWrapping.Wrap;
        warning.Margin=new(0,3,0,3);body.Children.Add(warning);
        var count=Choice(["1 junction box","2 junction boxes","3 junction boxes","4 boxes · REC edge layout"],2);
        var plusSide=Choice(["+ on left from rear","+ on right from rear","Unknown · simulate + on left"],2);
        body.Children.Add(count);body.Children.Add(plusSide);
        TextBox Field(string name)
        {
            var box=Input("");box.Width=79;box.Tag=name;
            var row=new DockPanel();DockIn(row,box,Dock.Right);
            row.Children.Add(Text(name,12));body.Children.Add(row);return box;
        }
        var top=Field("From top (%)");var inset=Field("Side inset (%)");
        var insetLabel=(TextBlock)((DockPanel)inset.Parent).Children[1];
        var leadP=Field("Positive lead (m)");var leadN=Field("Negative lead (m)");
        var details=new Expander{Header="Rear view and junction boxes",Content=body,Margin=new(0,2,0,4)};
        Add(details);
        Module source=Module.Default;bool filling=false;
        string[] start=[];
        string[] Values()=>[count.SelectedIndex.ToString(),plusSide.SelectedIndex.ToString(),top.Text,inset.Text,leadP.Text,leadN.Text];
        RearSpec? Result()
        {
            if(Values().SequenceEqual(start))return source.Rear;
            var prior=source.RearData;
            int n=count.SelectedIndex+1;
            bool boxesChanged=start[0]!=count.SelectedIndex.ToString();
            float? ChangedValue(TextBox box,int index,float? known,float max)=>
                box.Text==start[index]?known:Read(box,0,max);
            string polarity=n==4?"B":plusSide.SelectedIndex switch {0=>"L",1=>"R",_=>"?"};
            return new(boxesChanged?n:prior.Boxes,
                n==4?null:boxesChanged?Read(top,0,100)/100:ChangedValue(top,2,prior.Row*100,100)/100,
                n==4?null:boxesChanged?Read(inset,0,n==1?100:50)/100:ChangedValue(inset,3,prior.Inset*100,n==1?100:50)/100,
                polarity,ChangedValue(leadP,4,prior.Plus,1000),ChangedValue(leadN,5,prior.Minus,1000),
                "User settings. Check against the panel label.",true);
        }
        void Redraw()
        {
            if(filling)return;
            var m=source with {Rear=Result()};
            var r=m.RearData;
            plusSide.IsEnabled=top.IsEnabled=inset.IsEnabled=!r.EdgeGroup;
            plusSide.Visibility=r.EdgeGroup?Visibility.Collapsed:Visibility.Visible;
            insetLabel.Text=r.Boxes==1?"From left (%)":"Side inset (%)";
            warning.Text=r.Description;
            caption.Text=$"Rear · {m.RearStatus}    + {m.LengthOf(true):0.####} m    − {m.LengthOf(false):0.####} m";
            drawing.Children.Clear();
            void Put(UIElement child,double x,double y)
            {Canvas.SetLeft(child,x);Canvas.SetTop(child,y);drawing.Children.Add(child);}
            double scale=Math.Min(141/m.Height,157/m.Width),w=scale*m.Width,h=scale*m.Height;
            double x=(238-w)/2,y=(158-h)/2;
            Put(new Rectangle{Width=w,Height=h,Fill=Paper,Stroke=Ink,StrokeThickness=2},x,y);
            int boxes=r.Boxes??3;
            double row=y+h*(r.Row??.5f),edge=r.Inset??.18f;
            for(int i=0;i<boxes;i++)
            {
                double cx=x+w*(boxes==1?r.Inset??.5f:edge+i*(1-2*edge)/(boxes-1));
                if(r.EdgeGroup)cx=x+w*.966;
                double cy=r.EdgeGroup?y+h*RearSpec.EdgeAt(i):row;
                Put(new Rectangle{Width=boxes==1?24:9,Height=8,Fill=Ink},cx-(boxes==1?12:4.5),cy-4);
            }
            foreach(bool left in new[]{true,false})
            {
                double cx=x+w*(boxes==1?r.Inset??.5f:left?edge:1-edge);
                bool plus=left==(r.Side!="R");
                if(r.EdgeGroup)
                {
                    cx=x+w*.966;row=y+h*RearSpec.EdgeAt(left?3:0);
                    plus=left;
                }
                double sign=left?-1:1;
                double end=cx+sign*Math.Min(36,scale*m.LengthOf(plus));
                double drop=m.LengthOf(plus)==0?0:row>116?-21:21;
                if(m.LengthOf(plus)==0)end=cx;
                var line=new Polyline{Stroke=Ink,StrokeThickness=1.7,Points=[new(cx,row),new(end,row+drop/2),new(end,row+drop)]};
                drawing.Children.Add(line);
                Put(Text((plus?"+":"−")+(r.HasPolarity?"":"?"),16,true),end-5,row+drop+(drop==0?-23:drop<0?-17:-4));
            }
        }
        void Changed()
        {
            if(filling)return;
            onChange();
            try{Redraw();}catch(InvalidOperationException){warning.Text="Check the entered values.";}
        }
        foreach(var box in new[]{top,inset,leadP,leadN})box.TextChanged+=(_,_)=>Changed();
        count.SelectionChanged+=(_,_)=>{
            if(filling)return;
            if(count.SelectedIndex==0)inset.Text="50";
            else if(insetLabel.Text.StartsWith("From left"))inset.Text="18";
            Changed();
        };
        plusSide.SelectionChanged+=(_,_)=>Changed();
        void Show(Module m)
        {
            filling=true;source=m;
            var r=m.RearData;
            plusSide.IsEnabled=top.IsEnabled=inset.IsEnabled=!r.EdgeGroup;
            count.SelectedIndex=(r.Boxes??3)-1;plusSide.SelectedIndex=r.Side=="R"?1:r.Side=="L"?0:2;
            top.Text=((r.Row??.5f)*100).ToString("0.###");inset.Text=((r.Inset??(r.Boxes==1?.5f:.18f))*100).ToString("0.###");
            leadP.Text=m.LengthOf(true).ToString("0.#####");leadN.Text=m.LengthOf(false).ToString("0.#####");
            start=Values();filling=false;Redraw();
        }
        return (Show,Result);
    }
}
