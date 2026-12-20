using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Mu68Calibration {
 sealed partial class Studio {
  static IEnumerable<T> ControlsOf<T>(DependencyObject obj) where T:FrameworkElement {
   if(obj is T)yield return (T)obj;
   foreach(object value in LogicalTreeHelper.GetChildren(obj))if(value is DependencyObject)
    foreach(var child in ControlsOf<T>((DependencyObject)value))yield return child;
  }
  static void VerifyMapping(Studio w){
   var saved=w.cfg;w.cfg=new Profile();w.cfg.Player[6]=2;w.cfg.Player[103]=1;
   w.cfg.Player[11]=0;w.cfg.Player[105]=38;w.cfg.Player[109]=0;w.cfg.V[1]=247;w.cfg.V[18]=101;
   var expected=Profile.Parse(w.cfg.Encode());expected.Player[6]=41;expected.Player[103]=2;
   w.ShowPage(1);
   var preset=ControlsOf<Button>(w.body).Single(b=>b.Content.ToString()=="套用蹲伏预设");
   preset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(w.cfg.Encode()==expected.Encode()&&w.dirty&&!w.cfg.RequiresModes,"preset touches only player C and LCtrl");
   Func<string,ComboBox> field=tag=>ControlsOf<ComboBox>(w.body).Single(c=>tag.Equals(c.Tag));
   var cMode=field("mode-6");var ctrl=field("mode-103");var tgt=field("target-6");
   Must(cMode.SelectedIndex==1&&ctrl.SelectedIndex==0&&tgt.SelectedIndex==2,"C and LCtrl share B");
   Must(!field("mode-26").IsEnabled&&!field("mode-41").IsEnabled&&!field("mode-133").IsEnabled,"ineligible triggers");
   tgt.SelectedIndex=Array.IndexOf(MapTargets,3);
   Must(w.cfg.Player[6]==67&&w.cfg.RequiresModes&&w.cfg.Player[9]==3&&w.cfg.Player[21]==3,"joining F/R preserves other bindings");
   cMode.SelectedIndex=0;
   Must(w.cfg.Player[6]==3&&!w.cfg.RequiresModes,"hold restores old compatibility");
   foreach(int target in MapTargets){
    tgt.SelectedIndex=Array.IndexOf(MapTargets,target);
    Must(ButtonModes.Target(w.cfg.Player[6])==target,"UI target "+target);
    if(!ButtonModes.CanToggle(target)){Must(!cMode.IsEnabled&&cMode.SelectedIndex==-1,"no mode for "+target);continue;}
    cMode.SelectedIndex=1;
    var p=Profile.Parse(w.cfg.Encode());
    Must(cMode.IsEnabled&&ButtonModes.IsToggle(p.Player[6])&&ButtonModes.Target(p.Player[6])==target,"UI toggle "+target);
    Must(p.RequiresModes==(target!=2&&target!=33),"old firmware gate "+target);
    cMode.SelectedIndex=0;
    Must(w.cfg.Player[6]==target,"UI hold "+target);
   }
   ControlsOf<Button>(w.body).Single(b=>"undo-6".Equals(b.Tag)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Must(w.cfg.Encode()==expected.Encode()&&cMode.SelectedIndex==1&&tgt.SelectedIndex==2,"per-input restore");
   w.watchEdit=true;w.ShowPage(1);field("target-6").SelectedIndex=3;field("mode-6").SelectedIndex=1;
   Must(w.cfg.RequiresModes&&w.cfg.Observer[6]==67&&w.cfg.Player[6]==41,"observer independent");
   w.cfg.Observer[6]=66;
   bool denied=false;try{w.cfg.Encode();}catch(InvalidDataException){denied=true;}
   Must(denied,"reject duplicate code");
   w.watchEdit=false;w.filter=5;w.ShowPage(1);
   Must(field("mode-6").SelectedIndex==1&&field("mode-103").SelectedIndex==0,"shared filter");
   w.filter=0;w.cfg=saved;w.ClearDirty();
   Console.WriteLine("PASS mapping UI controls, 39 trigger targets, shared filter, preset, restore, profile gates");
  }
 }
}
