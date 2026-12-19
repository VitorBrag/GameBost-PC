using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace GameBoost
{
    public sealed partial class MainWindow
    {
        List<InstalledGame> library;
        readonly Dictionary<string,ImageSource> gameCovers=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,FrameworkElement> gameProfileCards=new Dictionary<string,FrameworkElement>(StringComparer.OrdinalIgnoreCase);
        string libraryFilter="";
        void RegisterGame(string path)
        {
            if(path==null)return;
            if(!GameScheduling.Eligible(path))
            {
                MessageBox.Show(this,"Escolha o executável do jogo fora das pastas do Windows e de anticheat.","Perfis de jogos");
                return;
            }
            if(!prefs.Games.Any(g=>Booster.Matches(g.Path,path)))prefs.Games.Add(new GameRule{Path=path});
            store.Save("perfis.json",prefs);ReloadCatalog();Navigate(page);
        }
        void GameLibraryPanel()
        {
            var panel=Design.Stack();
            panel.Children.Add(Design.Label("Biblioteca de jogos",19,null,true));
            Design.Gap(panel,10);
            var scan=Design.Button("Buscar jogos instalados",()=>Work("Buscar bibliotecas de jogos",async()=>{
                library=await Task.Run((Func<List<InstalledGame>>)GameLibrary.Scan);
                gameCovers.Clear();
                Navigate(page);
            }));
            var filters=Design.Columns(-1,10,166);
            var search=SearchBox("Filtrar jogos por nome ou plataforma");
            search.Text=libraryFilter;
            var caption=Design.Label("Filtrar biblioteca",12,Design.Muted);
            panel.Children.Add(caption);Design.Gap(panel,4);
            Design.Put(filters,search,0);Design.Put(filters,scan,2);panel.Children.Add(filters);
            Design.Gap(panel,11);
            var count=Design.Label("",12,Design.Muted);
            panel.Children.Add(count);Design.Gap(panel,10);
            var tiles=new AdaptiveTiles(174,4);
            panel.Children.Add(tiles);
            var pageIndex=0;
            const int pageSize=12;
            Action populate=null;
            var previous=Design.Button("Anterior",()=>{pageIndex--;populate();});
            var next=Design.Button("Próxima",()=>{pageIndex++;populate();});
            var pagination=Toolbar(previous,next);pagination.Margin=new Thickness(0,10,0,0);
            panel.Children.Add(pagination);
            populate=()=>{
                var matches=LibraryEntries().Where(game=>(game.Name+" "+game.Platform).IndexOf(libraryFilter,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
                int pages=Math.Max(1,(matches.Count+pageSize-1)/pageSize);
                pageIndex=Math.Max(0,Math.Min(pageIndex,pages-1));
                count.Text=matches.Count==0?(library==null?"Busque jogos instalados ou adicione um executável.":"Nenhum jogo encontrado."):
                    matches.Count+" "+(matches.Count==1?"jogo":"jogos")+(pages>1?"   ·   Página "+(pageIndex+1)+" de "+pages:"");
                tiles.Children.Clear();
                foreach(var item in matches.Skip(pageIndex*pageSize).Take(pageSize))tiles.Children.Add(GameTile(item));
                previous.IsEnabled=pageIndex>0;next.IsEnabled=pageIndex+1<pages;
                pagination.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
            };
            search.TextChanged+=(s,e)=>{libraryFilter=search.Text.Trim();pageIndex=0;populate();};
            populate();
            Card(panel);
        }

        IEnumerable<InstalledGame> LibraryEntries()
        {
            var available=library??new List<InstalledGame>();
            foreach(var game in available)yield return game;
            foreach(var rule in prefs.Games.Where(rule=>!available.Any(game=>BelongsToGame(rule.Path,game))))
            {
                yield return new InstalledGame{Name=Path.GetFileNameWithoutExtension(rule.Path),Directory=Path.GetDirectoryName(rule.Path),
                    Executable=rule.Path,Platform=GameLibrary.PlatformForPath(rule.Path)??"Executável local"};
            }
        }

        static bool BelongsToGame(string path,InstalledGame game)
        {
            return Booster.Matches(path,game.Executable)||(!string.IsNullOrEmpty(game.Directory) &&
                path.StartsWith(game.Directory.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));
        }

        FrameworkElement GameTile(InstalledGame item)
        {
            var content=Design.Stack();
            var art=new Border{Height=118,Background=Design.HeroFill,CornerRadius=new CornerRadius(10),ClipToBounds=true};
            var cover=LoadCover(item.CoverPath);
            if(cover!=null)art.Background=new ImageBrush(cover){Stretch=Stretch.UniformToFill};
            else
            {
                var icon=AppIcon(item.Executable);
                if(icon!=null)art.Child=new Image{Source=icon,Width=42,Height=42};
                else
                {
                    var glyph=Design.Icon("\uE7FC",32,Design.Muted);glyph.HorizontalAlignment=HorizontalAlignment.Center;
                    art.Child=glyph;
                }
            }
            content.Children.Add(art);Design.Gap(content,9);
            var title=Design.Label(item.Name,14,null,true);
            title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            content.Children.Add(title);
            var rule=prefs.Games.FirstOrDefault(candidate=>BelongsToGame(candidate.Path,item));
            content.Children.Add(Design.Label(item.Platform+(rule!=null?"  ·  "+(rule.SessionProfile??"Normal"):""),11,Design.Muted));
            var button=Design.Button("",()=>{
                if(rule!=null)
                {
                    FrameworkElement profile;
                    if(gameProfileCards.TryGetValue(rule.Path,out profile))profile.BringIntoView();
                    return;
                }
                var dialog=new OpenFileDialog{InitialDirectory=item.Directory,Filter="Executáveis (*.exe)|*.exe",
                    FileName=item.Executable??"",CheckFileExists=true,Title="Confirme o executável do jogo"};
                if(dialog.ShowDialog(this)==true)RegisterGame(dialog.FileName);
            });
            button.Content=content;button.Background=Design.Soft;button.Padding=new Thickness(8,8,8,10);
            button.HorizontalAlignment=button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.ToolTip=rule==null?"Cadastrar "+item.Name:"Abrir perfil de "+item.Name;
            System.Windows.Automation.AutomationProperties.SetName(button,(string)button.ToolTip);
            button.MouseEnter+=(s,e)=>Motion.Reveal(art,3,155);
            return button;
        }

        ImageSource LoadCover(string path)
        {
            if(string.IsNullOrEmpty(path)||!Trust.Local(path))return null;
            ImageSource cached;
            if(gameCovers.TryGetValue(path,out cached))return cached;
            try
            {
                if(new FileInfo(path).Length<=8*1024*1024)
                using(var stream=File.OpenRead(path))
                {
                    var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth=400;image.StreamSource=stream;image.EndInit();image.Freeze();
                    if(gameCovers.Count>=36)gameCovers.Clear();
                    gameCovers[path]=image;return image;
                }
            }
            catch(SystemException){}
            return null;
        }
        void AddSessionProfile(StackPanel panel,GameRule rule)
        {
            if(!GameScheduling.Eligible(rule.Path))return;
            var labels=Design.Row();
            labels.Children.Add(Design.Label("Perfil de sessão",12,Design.Muted));Design.Gap(labels,8);
            var profile=new ComboBox{ItemsSource=GameSessionProfiles.Names,SelectedItem=rule.SessionProfile??"Normal",Width=145};
            labels.Children.Add(profile);Design.Gap(labels,8);
            labels.Children.Add(Design.Button("Autorizar perfil",()=>{
                var name=profile.SelectedItem as string;
                if(name==null)return;
                var ids=GameSessionProfiles.Options(name);
                var summary=string.Join("\n",catalog.Where(o=>ids.Contains(o.Id)).Select(o=>"• "+o.Title));
                if(ids.Length>0 && !Confirm("Autorizar Ultra Gaming",summary+"\n\nAs preferências voltam aos valores anteriores quando os jogos autorizados forem fechados."))return;
                rule.SessionProfile=name;
                store.Save("perfis.json",prefs);Navigate(page);
            }));
            panel.Children.Add(labels);
            panel.Children.Add(Design.Label("Perfil autorizado   "+(rule.SessionProfile??"Normal"),12,Design.Muted));
            var genre=new ComboBox{ItemsSource=new[]{"FPS competitivo","Battle Royale","MMORPG","MOBA","RPG","Soulslike","Mundo aberto","Simulação"},
                SelectedItem=rule.Genre,Width=160,HorizontalAlignment=HorizontalAlignment.Left,ToolTip="Organizar o perfil pelo gênero do jogo"};
            genre.SelectionChanged+=(s,e)=>{rule.Genre=genre.SelectedItem as string;store.Save("perfis.json",prefs);};
            panel.Children.Add(genre);Design.Gap(panel,8);
            var media=new CheckBox{IsChecked=rule.LowerOptionalPriority,Content=Design.Label("Reduzir prioridade de players opcionais durante este jogo",13)};
            media.Click+=(s,e)=>{
                if(media.IsChecked==true&&!Confirm("Autorizar prioridade de players",
                    "Usar prioridade abaixo do normal para VLC e Windows Media Player desta sessão enquanto o jogo estiver aberto? A reprodução pode responder mais lentamente."))
                {media.IsChecked=false;return;}
                rule.LowerOptionalPriority=media.IsChecked==true;store.Save("perfis.json",prefs);
            };
            panel.Children.Add(media);Design.Gap(panel,8);
        }
    }
}
