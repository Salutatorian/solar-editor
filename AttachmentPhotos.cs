using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SolarEditor;

partial class Studio
{
    // Public product references. No photos are bundled in the executable or source.
    static string? ProductPhoto(Support family)=>family switch
    {
        Support.CrossRail=>"https://www.ironridge.com/wp-content/uploads/2017/10/slotted_l-foot-d4cd53f27faf4b644e20c0b54e055c26.jpg",
        Support.TPost=>"https://solarelios.com/wp-content/uploads/2026/05/elios-black-t-foot-bracket-solar-roof-mount.avif",
        Support.FlashFoot=>"https://www.ironridge.com/wp-content/uploads/2020/08/ff2_exploded.jpg",
        Support.TileHook=>"https://www.ironridge.com/wp-content/uploads/2019/05/QM-ATH-NEW.jpg",
        Support.MiniRail=>"https://catalogue.k2-systems.com/media/9f/1f/83/2004211-MD01.jpg",
        Support.Tripod=>"https://www.renogy.com/cdn/shop/files/24106befd68932902870a810695a21edd618fbb121bd6a4107752239c807556d__28390__03887.1708596116.1280.1280.jpg",
        Support.BalconyHook=>"https://www.sic-solar.com/uploadfile/202401/27/09767fb1b8b21644d9241de249c1f23e.jpg",
        Support.GroundPost=>"https://www.ironridge.com/wp-content/uploads/2020/08/gm_system-1024x559.jpg",
        Support.SunGoldFrame=>"https://sungoldpower.com/cdn/shop/files/01-2_f06f15e0-ecba-4d83-9c80-10a4c4222bc0_600x.jpg?v=1762302319",
        Support.HingedTriangle=>"https://www.renogy.com/cdn/shop/files/24106befd68932902870a810695a21edd618fbb121bd6a4107752239c807556d__28390__03887.1708596116.1280.1280.jpg",
        Support.SocketLegs=>"https://www.sic-solar.com/uploadfile/202407/10/42e3e8013dc0bac4cfa2e2c0a30c68a5.jpg",
        Support.Stanchion=>"https://images.squarespace-cdn.com/content/v1/565e3134e4b0dd08349a50c5/1464820344738-7YM48750NXB15PHC4MX6/FastJack",
        Support.BondedBase=>"https://solarstack.com/wp-content/uploads/2025/01/STAC-Standard-8-1.png",
        _=>null
    };

    void SetupPhoto(Button toggle,Panel host,ComboBox family)
    {
        var reference=new Image{Name="ReferencePhoto",Stretch=Stretch.Uniform,IsHitTestVisible=false};
        var panel=new Grid{Background=White,Visibility=Visibility.Collapsed};
        var loading=Text("Loading photo…",12,false,Muted);
        loading.TextWrapping=TextWrapping.Wrap;loading.HorizontalAlignment=HorizontalAlignment.Center;
        loading.Margin=new(8);
        panel.Children.Add(reference);panel.Children.Add(loading);
        host.Children.Add(panel);
        int ticket=0;
        void Reset()
        {
            ticket++;
            panel.Visibility=Visibility.Collapsed;reference.Source=null;
            toggle.Content="Photo";
            toggle.Visibility=family.SelectedIndex>=0 && ProductPhoto(ChosenMount(family).Type)!=null?
                Visibility.Visible:Visibility.Collapsed;
        }
        family.SelectionChanged+=(_,_)=>Reset();
        Reset();
        toggle.ToolTip="Show a manufacturer photo beside the model (online)";
        toggle.Click+=(_,_)=>Attempt(()=>{
            if(panel.IsVisible){Reset();return;}
            string? url=ProductPhoto(ChosenMount(family).Type);
            if(url==null)return;
            int current=++ticket;
            toggle.Content="3D only";
            panel.Visibility=Visibility.Visible;
            loading.Text="Loading photo…";loading.Visibility=Visibility.Visible;
            var image=new BitmapImage();
            void Failed()
            {
                if(ticket==current)loading.Text="Photo unavailable. Open the product link below.";
            }
            void Ready()
            {
                if(ticket!=current)return;
                try
                {
                    reference.Source=new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0);
                    loading.Visibility=Visibility.Collapsed;
                }
                catch(NotSupportedException){Failed();}
            }
            image.DownloadCompleted+=(_,_)=>Ready();
            image.DownloadFailed+=(_,_)=>Failed();image.DecodeFailed+=(_,_)=>Failed();
            try
            {
                image.BeginInit();image.DecodePixelWidth=430;
                image.UriSource=new Uri(url);image.EndInit();
                if(!image.IsDownloading && image.PixelHeight>1)Ready();
            }
            catch(Exception){Failed();}
        });
    }
}
