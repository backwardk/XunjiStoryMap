using System;
using System.Collections.Generic;
using System.Linq;

namespace Xunji.Product
{
    public sealed partial class BeaconBrowserModel
    {
        public RouteJumpEntry MatchedRoute=>RouteLookup.MatchChoice(this,RouteVariants);
    }

    // 搜索只改变显示顺序。前情选项由玩家决定，动身仍由原登记逐项核对。
    internal static class RouteLookup
    {
        private static bool Contains(string text,string term)=>text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;

        internal static bool Matches(RouteJumpRegistry registry,RouteChart chart,RouteJumpEntry route,string[] terms)
        {
            var node=chart?.Find(route.Mission);
            var text=string.Join(" ",route.Title,route.Mission,route.ViaTitle,registry.ViaCaption(route),
                registry.OriginHint(route),route.TimeLabel);
            foreach(var term in terms)
            {
                if(Contains(text,term))continue;
                if(node==null || !node.People.Any(name=>Contains(name,term)))return false;
            }
            return true;
        }

        // 出使等来路只有章节按钮。关键词须落在同一条来路上，不拼合两项任务。
        private static bool SideMatch(BeaconEvent chapter,RouteJumpEntry route,int year,string[] terms)
        {
            if(route==null || !route.SideStory || year!=0 && route.Year!=0 && route.Year!=year)return false;
            bool hit=false;
            foreach(var term in terms)
            {
                if(Contains(route.Title,term))hit=true;
                else if(!Contains(chapter.Title,term) && !Contains(chapter.Place,term))return false;
            }
            return hit;
        }

        internal static BeaconEvent[] IncludeSideRoutes(BeaconBrowserModel page,BeaconEvent[] results)
        {
            if(page.Query.Length==0 || !page.RoutesAvailable || page.RomanceMode || page.ShowRouteIndex)return results;
            var terms=BeaconCatalog.QueryTerms(page.Query);
            var visible=new List<BeaconEvent>(results);
            foreach(var chapter in page.Catalog.Events)
            {
                if(visible.Contains(chapter) || page.CriticalOnly && chapter.Importance=="normal" ||
                    page.Year!=0 && !chapter.Years.Contains(page.Year))continue;
                foreach(var id in MenuEntryRegistry.Current.RoutesFor(chapter.Id))
                    if(SideMatch(chapter,page.Routes.Find(id,page.Catalog.Build),page.Year,terms))
                    {visible.Add(chapter);break;}
            }
            return visible.ToArray();
        }

        internal static RouteJumpEntry[] Prioritize(BeaconBrowserModel page,IEnumerable<RouteJumpEntry> entries)
        {
            if(page.Query.Length==0 || page.RomanceMode)return entries.ToArray();
            var terms=BeaconCatalog.QueryTerms(page.Query);
            return entries.OrderByDescending(r=>SideMatch(page.Selected,r,page.Year,terms)).ToArray();
        }

        internal static RouteJumpEntry MatchChoice(BeaconBrowserModel page,RouteJumpEntry[] variants)
        {
            if(!page.ShowRouteIndex || page.Query.Length==0 || variants.Length<2)return null;
            var terms=BeaconCatalog.QueryTerms(page.Query);
            RouteJumpEntry match=null;
            foreach(var route in variants)
                if(Matches(page.Routes,page.Chart,route,terms))
                {
                    if(match!=null)return null;
                    match=route;
                }
            return match;
        }
    }
}
