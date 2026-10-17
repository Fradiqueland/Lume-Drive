from pathlib import Path
import xml.etree.ElementTree as E
p='http://schemas.microsoft.com/winfx/2006/xaml/presentation';x='http://schemas.microsoft.com/winfx/2006/xaml'
E.register_namespace('',p);E.register_namespace('x',x)
path=Path(__file__).resolve().parent/'src/MainWindow.xaml';tree=E.parse(path);r=tree.getroot();q=lambda n:'{'+p+'}'+n
def parse(s):return E.fromstring('<Grid xmlns="'+p+'" xmlns:x="'+x+'">'+s+'</Grid>')[0]
resources=r.find(q('Window.Resources'))
combo=next(e for e in resources if e.tag==q('Style') and e.get('TargetType')=='ComboBox')
combo.append(parse('<Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>'))
combo.append(parse('''<Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox"><Grid>
<ToggleButton Focusable="False" IsChecked="{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}" ClickMode="Press"><ToggleButton.Template><ControlTemplate TargetType="ToggleButton"><Border Background="{DynamicResource InputBackground}" BorderBrush="{DynamicResource BorderBrush}" BorderThickness="1" CornerRadius="16"><TextBlock Text="⌄" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,12,0" Foreground="{DynamicResource TextBrush}"/></Border></ControlTemplate></ToggleButton.Template></ToggleButton>
<ContentPresenter IsHitTestVisible="False" Margin="12,8,30,8" HorizontalAlignment="Left" VerticalAlignment="Center" Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}" ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}"/>
<Popup x:Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade"><Border MinWidth="{TemplateBinding ActualWidth}" Background="{DynamicResource Surface}" BorderBrush="{DynamicResource BorderBrush}" BorderThickness="1" CornerRadius="12" Padding="5"><ScrollViewer MaxHeight="300" CanContentScroll="True"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer></Border></Popup>
</Grid><ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>'''))
item=next(e for e in resources if e.tag==q('Style') and e.get('TargetType')=='ComboBoxItem')
item.append(parse('''<Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem"><Border x:Name="Choice" Background="{DynamicResource Surface}" CornerRadius="8" Padding="10,8"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="Choice" Property="Background" Value="{DynamicResource SelectionBrush}"/></Trigger><Trigger Property="IsSelected" Value="True"><Setter TargetName="Choice" Property="Background" Value="{DynamicResource SelectionBrush}"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>'''))
search=next(e for e in r.iter() if e.get('{'+x+'}Name')=='Search');parent=next(e for e in r.iter() if search in list(e));parent.remove(search)
holder=parse('<Grid><TextBlock x:Name="SearchHint" Text="Pesquisar ficheiros" VerticalAlignment="Center" Margin="6,0,0,0" Foreground="{DynamicResource Muted}" IsHitTestVisible="False"/></Grid>');holder.insert(0,search);parent.append(holder)
E.indent(tree,space='  ');tree.write(path,encoding='utf-8')
