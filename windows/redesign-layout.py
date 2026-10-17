from pathlib import Path
import xml.etree.ElementTree as E
root=Path(__file__).resolve().parent
p='http://schemas.microsoft.com/winfx/2006/xaml/presentation'; x='http://schemas.microsoft.com/winfx/2006/xaml'
E.register_namespace('',p);E.register_namespace('x',x)
path=root/'src/MainWindow.xaml';tree=E.parse(path);window=tree.getroot()
def q(n):return '{'+p+'}'+n
def name(n):return '{'+x+'}'+n
def el(tag,attrs=None,text=None):
    e=E.Element(q(tag),attrs or {})
    if text:e.set('Text',text)
    return e
def find(n):return next(e for e in window.iter() if e.get(name('Name'))==n)
def parse(s):return E.fromstring('<Grid xmlns="'+p+'" xmlns:x="'+x+'">'+s+'</Grid>')[0]
resources=window.find(q('Window.Resources'))
window.set('Width','1440');window.set('MinWidth','1120');window.set('Background','{DynamicResource AppBackground}');window.set('Foreground','{DynamicResource TextBrush}')
old=window.find(q('Grid'));side=old[1];center=old[2];detail=old[3]
window.remove(old)
shell=el('Grid',{'Background':'{DynamicResource AppBackground}','UseLayoutRounding':'True','TextOptions.TextFormattingMode':'Display'})
shell.append(parse('<Grid.ColumnDefinitions><ColumnDefinition Width="244"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>'))
shell.append(parse('<Grid.RowDefinitions><RowDefinition Height="78"/><RowDefinition Height="*"/></Grid.RowDefinitions>'))
window.append(shell)
brand=parse('<StackPanel Orientation="Horizontal" Margin="26,0,0,0" VerticalAlignment="Center"><Border Background="{DynamicResource Accent}" CornerRadius="11" Width="34" Height="34"><TextBlock Text="L" FontWeight="Bold" Foreground="White" FontSize="23" HorizontalAlignment="Center" VerticalAlignment="Center"/></Border><TextBlock Text="Lume Drive" FontSize="23" FontWeight="SemiBold" Margin="12,0,0,0" VerticalAlignment="Center"/></StackPanel>');shell.append(brand)
header=center[1];center.remove(header);header.set('Grid.Column','1');header.set('Margin','22,0,22,0');header.set('VerticalAlignment','Center')
searchBorder=header[1];searchBorder.set('CornerRadius','28');searchBorder.set('Background','{DynamicResource InputBackground}');searchBorder.set('BorderThickness','0');searchBorder.set('MaxWidth','900')
header.remove(header[2]);header.append(parse('<StackPanel Grid.Column="1" Orientation="Horizontal" Margin="16,0,0,0"><Button x:Name="ThemeToggle" Content="☾" FontSize="22" Padding="13,5" ToolTip="Aparência" Background="Transparent" BorderThickness="0"/><Button x:Name="Settings" Content="⚙" FontSize="23" Padding="13,5" ToolTip="Definições" Background="Transparent" BorderThickness="0"/><Button x:Name="AccountsShortcut" Content="Telegram" Background="{DynamicResource Accent}" Foreground="White" BorderThickness="0"/></StackPanel>'));shell.append(header)
# Keep the existing named navigation controls and language/author bindings.
sideGrid=side[0][0];nav=sideGrid[2];bottom=sideGrid[3]
nav.remove(nav[0]);
for element in list(nav):
    if element.tag==q('TextBlock') or element.tag==q('Border'):nav.remove(element)
nav.insert(0,parse('<Button x:Name="NewMenu" Content="+  Novo" FontSize="16" Background="{DynamicResource Surface}" Padding="22,16" Margin="4,4,60,18" HorizontalContentAlignment="Left"/>'))
nav.append(parse('<Button x:Name="NavSettings" Style="{StaticResource NavButton}" Content="Definições"/>'))
for element in list(bottom):
    if element.tag==q('Border') or (element.tag==q('TextBlock') and element.get('Text')=='●  Modo local'):bottom.remove(element)
bottom.append(parse('<Border BorderBrush="{DynamicResource BorderBrush}" BorderThickness="0,1,0,0" Padding="4,16,4,0" Margin="0,14,0,0"><StackPanel><TextBlock Text="Biblioteca local" FontWeight="SemiBold"/><TextBlock x:Name="StorageText" Text="0 B" TextWrapping="Wrap" Foreground="{DynamicResource Muted}" FontSize="12" Margin="0,8,0,0"/></StackPanel></Border>'))
sidebar=el('DockPanel',{'Grid.Row':'1','Margin':'14,0,14,20'});bottom.set('DockPanel.Dock','Bottom');bottom.set('Grid.Row','0');sidebar.append(bottom);nav.set('Grid.Row','0');sidebar.append(el('ScrollViewer',{'VerticalScrollBarVisibility':'Auto','HorizontalScrollBarVisibility':'Disabled'}));sidebar[-1].append(nav);shell.append(sidebar)
canvas=el('Border',{'Grid.Row':'1','Grid.Column':'1','Margin':'0,0,18,18','Background':'{DynamicResource Surface}','BorderBrush':'{DynamicResource BorderBrush}','BorderThickness':'1','CornerRadius':'26','Padding':'26,24,22,18'})
canvasGrid=el('Grid');canvasGrid.append(parse('<Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition x:Name="DetailsColumn" Width="0"/></Grid.ColumnDefinitions>'));canvas.append(canvasGrid);shell.append(canvas)
center.set('Grid.Column','0');center.set('Margin','0');center[0].remove(center[0][0])
for child in center:
    if 'Grid.Row' in child.attrib:child.set('Grid.Row',str(int(child.get('Grid.Row'))-1))
canvasGrid.append(center)
detail.set('Grid.Column','1');detail.set(name('Name'),'DetailsPane');detail.set('Visibility','Collapsed');detail.set('Margin','18,0,0,0');detail.set('Background','{DynamicResource Surface}');detail[0][0].set('Margin','18,4,0,12');canvasGrid.append(detail)
# Compact category cards become direct filters while keeping their counts.
summary=center[2];summary.set('Margin','0,0,0,20')
for index,(border,buttonName) in enumerate(zip(list(summary)[1:],['DocumentsSummary','ImagesSummary','MediaSummary','FoldersSummary'])):
    if index<3:
        content=border[0];border.remove(content);button=el('Button',{name('Name'):buttonName,'Margin':'0','Padding':'0','Background':'Transparent','BorderThickness':'0','HorizontalContentAlignment':'Left'});button.append(content);border.append(button)
    border.set('Background','{DynamicResource SoftSurface}');border.set('BorderBrush','{DynamicResource BorderBrush}');border.set('BorderThickness','1');border.set('CornerRadius','16');border.set('Padding','14,12')
    for text in border.iter(q('TextBlock')):text.set('Foreground','{DynamicResource TextBrush}' if 'Name' not in ''.join(text.attrib.keys()) else '{DynamicResource Muted}')
find('PageTitle').set('FontSize','27');find('PageDescription').set('Visibility','Collapsed')
empty=find('EmptyState');empty[0].set('Text','▱');empty[0].set('Foreground','{DynamicResource Accent}');empty.insert(3,parse('<StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,22,0,0"><Button x:Name="EmptyImport" Content="↑  Importar" Background="{DynamicResource Accent}" Foreground="White" BorderThickness="0"/><Button x:Name="EmptyFolder" Content="+  Pasta"/></StackPanel>'));find('Demo').set('FontSize','12');find('Demo').set('Background','Transparent');find('Demo').set('BorderThickness','0')
# Resource-backed colours support a coherent light/dark appearance.
mapping={'#7061E8':'Accent','#8C7AF0':'Accent','#8879F4':'Accent','#A79EDE':'Accent','#F6F7FB':'AppBackground','#F7F8FB':'SoftSurface','#F0EDFF':'SelectionBrush','#F3F0FC':'SoftSurface','#35394D':'TextBrush','#25283D':'TextBrush','#B8BED3':'TextBrush','#E5E5EF':'TextBrush','#DCD6FF':'TextBrush','#37354F':'SelectionBrush','#B8A9FF':'Accent','#E3E5EF':'BorderBrush','#E1E4ED':'BorderBrush','#E7E9F1':'BorderBrush','#E6E8F0':'BorderBrush','#E8EAF2':'BorderBrush','#EEF0F5':'BorderBrush','#E8E4F6':'SoftSurface'}
muted={'#858A9D','#8F94A9','#878C9F','#8D92A5','#969AAD','#9499AA','#8C91A3','#757B90','#9A9EAC','#959AAD','#787F9D'}
for element in window.iter():
    for key,value in list(element.attrib.items()):
        prop=element.get('Property') if key=='Value' else key
        if prop not in ('Background','Foreground','BorderBrush'):continue
        if value in mapping:element.set(key,'{DynamicResource '+mapping[value]+'}')
        elif value in muted:element.set(key,'{DynamicResource Muted}')
        elif value=='White' and prop=='Background':element.set(key,'{DynamicResource Surface}')
    if element.tag==q('Border') and element.get(name('Name'))=='Surface':element.set('CornerRadius','20');element[0].set('HorizontalAlignment','{TemplateBinding HorizontalContentAlignment}')
# Dark dropdowns/list entries use system colour keys from the same palette.
textbox=next(e for e in resources if e.tag==q('Style') and e.get('TargetType')=='TextBox');textbox.append(el('Setter',{'Property':'Foreground','Value':'{DynamicResource TextBrush}'}))
for tag in ('ComboBoxItem','PasswordBox','ListBox'):
    st=el('Style',{'TargetType':tag});st.append(el('Setter',{'Property':'Foreground','Value':'{DynamicResource TextBrush}'}));st.append(el('Setter',{'Property':'Background','Value':'{DynamicResource Surface}'}));resources.append(st)
E.indent(tree,space='  ');tree.write(path,encoding='utf-8',xml_declaration=False)
