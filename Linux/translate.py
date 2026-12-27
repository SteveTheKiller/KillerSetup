"""Translates KillerSetup's WPF XAML into Linux/gen. Run it before every Linux build.
The translator itself is the family's, in Kit/wpf2ava.py; this file holds only what is KillerSetup's."""
import os, re, sys
sys.dont_write_bytecode=True
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'Kit'))
import wpf2ava as w
w.configure(namespaces='xmlns:kui="using:KillerSetup.Controls" xmlns:wizard="using:KillerSetup.Features.Wizard"',
    rows={'AppList':'wizard:AppChoice','RunRowTemplate':'local:RunRow','FoundRowTemplate':'local:FoundRow'})
w.themes_and_languages()
def linux_wording():
    """A string with a ...Linux twin shows the twin's text here, so shared code and XAML keep asking for one key."""
    folder=os.path.join(w.OUT,'Strings')
    for f in os.listdir(folder):
        p=os.path.join(folder,f); s=open(p,encoding='utf-8').read()
        twins=dict(re.findall(r'x:Key="(\w+)Linux"[^>]*>([^<]*)<',s))
        s=re.sub(r'(x:Key="(\w+)"[^>]*>)([^<]*)',lambda m:m[1]+twins.get(m[2],m[3]),s)
        with open(p,'w',encoding='utf-8',newline='\n') as out: out.write(s)
linux_wording()
CONTROLS={'WordmarkFont','WordmarkAccentFont','BrandSansFont','PrimaryButton','OutlineButton','BareButton','TextBox','DarkTextBox',
 'RailButton','ChromeButton','ChromeCloseButton','SurfaceButton','SurfaceToggle','MenuIcon','CardMenu','CardSlot','CardLabel','CardCaptionWidth','CardQuickButton','CardSwatch','CardSegment','CardToggle',
 'OverlayCloseButton','CheckBox','RadioButton','ThemeRadio','ThemeCheck','AccentDot','PanelMenuItem','DialogCard','Card','DangerRed','WarningAmber','InfoBlue','KsToggle','FlyoutCard','FlyoutGrain',
 'ScrollCueBase','ScrollTopCue','ScrollBottomCueBrush','ScrollBottomCue','ScrollLeftCueBrush','ScrollLeftCue','ScrollRightCue'}
w.run('Controls.xaml (used part)',lambda:w.dictionary('Controls/Controls.xaml',CONTROLS))
def main_window():
    load=w.load
    def named(p):
        e=load(p)
        for b in e.getElementsByTagName('Border'):   # the Linux frame drags the window by it
            if b.getAttribute('Height')=='{DynamicResource TitleBarHeight}': b.setAttribute('x:Name','TitleBarGrid'); break
        # Avalonia won't make the wordmark's line shorter than its margins, so its letters already start higher than in WPF.
        lifts=[t for t in e.getElementsByTagName('TranslateTransform') if t.getAttribute('Y')=='-5']
        if len(lifts)!=1: raise SystemExit("translate: expected one wordmark lift, the title bar's, found %d"%len(lifts))
        lifts[0].setAttribute('Y','-1.1'); w.hand['wordmark lift']+=1
        return e
    write=w.write
    def states(p,s):   # Linux/Compat.KillerSetup.cs gives the tile these classes and the text
        for a,b in(('^[IsRoomy=True]','^.roomy'),('^[IsTight=True]','^.tight'),
            ('<ControlTheme x:Key="AppTileStyle"','<ControlTheme x:Key="AppTileStyle" x:DataType="wizard:AppChoice"'),
            ('{Binding StateText, Mode=OneWay,','{Binding (kui:TileState.Text), Mode=OneWay,')):
            if p.endswith('.axaml') and a not in s: raise SystemExit('translate: the tile no longer has '+a)
            s=s.replace(a,b)
        write(p,s)
    w.load=named; w.write=states
    try: w.window('Shell/MainWindow')
    finally: w.load=load; w.write=write
w.run('MainWindow.xaml',main_window)
w.run('ConfirmDialog.xaml',lambda:w.dialog('Controls/ConfirmDialog'))
w.report()
