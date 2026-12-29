using System;
using System.Globalization;
using System.Text.RegularExpressions;
namespace AdaStudio.LocalCore;

internal static class Local
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    public static string Normalize(string text) => Regex.Replace(text.Trim().TrimEnd('?', '!', '.').ToLower(Turkish), @"\s+", " ");
    public static string Answer(string text,string profile,DateTime now)=>new Dialogue().Quick(text,profile,new(),now);
}
