# Clicks "Allow" on Inventor's unsigned add-in prompt, but only for OUR recorded Inventor pid and only when the prompt is about
# the Dutchman Export add-in. Loops for up to $Minutes. Log: allow-addin.log beside this script.
# -GuardDir: folder with inv-guard.ps1; -GuardBase: folder the guard keeps its pid files in.
param([int]$Minutes = 6,
      [Parameter(Mandatory=$true)][string]$GuardDir,
      [Parameter(Mandatory=$true)][string]$GuardBase)
$cs = @'
using System;using System.Text;using System.Runtime.InteropServices;
public class A{
 public delegate bool EP(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumWindows(EP p,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,EP p,IntPtr l);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,StringBuilder l);
 static string G(IntPtr h){var t=new StringBuilder(512);SendMessage(h,0x000D,(IntPtr)512,t);return t.ToString();}
 static string T(IntPtr h){var t=new StringBuilder(512);GetWindowText(h,t,512);return t.ToString();}
 static string C(IntPtr h){var t=new StringBuilder(256);GetClassName(h,t,256);return t.ToString();}
 public static string Run(uint pid){var o=new StringBuilder();
  EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p!=pid)return true;
   string t=T(h); o.AppendLine("top "+h.ToInt64()+" cls="+C(h)+" title=["+t+"]");
   if(t.StartsWith("Add-In Manager")){ bool ours=false; IntPtr allow=IntPtr.Zero;
     EnumChildWindows(h,(c,l2)=>{string cc=C(c);string ct=cc=="Edit"?G(c):T(c); o.AppendLine("   child cls="+cc+" text=["+(ct.Length>80?ct.Substring(0,80):ct)+"]");
       if(ct.IndexOf("Dutchman",StringComparison.OrdinalIgnoreCase)>=0)ours=true;
       if(ct.Replace("&","")=="Allow")allow=c; return true;},IntPtr.Zero);
     if(ours&&allow!=IntPtr.Zero){SendMessage(allow,0x00F5,IntPtr.Zero,IntPtr.Zero);o.AppendLine("CLICKED Allow");}
   }
   return true;},IntPtr.Zero);return o.ToString();}
}
'@
Add-Type -TypeDefinition $cs
. (Join-Path $GuardDir 'inv-guard.ps1')
$log = Join-Path $PSScriptRoot 'allow-addin.log'
$end = (Get-Date).AddMinutes($Minutes); $last = ''; $loggedNoPid = $false
while ((Get-Date) -lt $end) {
  $p = Get-OwnPid $GuardBase
  if ($p) { $r = [A]::Run([uint32]$p).Trim(); if ($r -and $r -ne $last) { Add-Content $log ("{0} pid {1}`n{2}" -f (Get-Date -Format o), $p, $r); $last = $r } }
  elseif (-not $loggedNoPid) { Add-Content $log ("{0} no own pid yet" -f (Get-Date -Format o)); $loggedNoPid = $true }
  Start-Sleep 3
}
