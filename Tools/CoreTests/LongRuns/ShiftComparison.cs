using System;
using System.Globalization;
using System.IO;
using CheeseCat;

static partial class Trading
{
    enum ShiftPolicy { Keep, FullRest, CoverTill }

    // Compare the same investments and customers at three staffing policies.
    // This observer is absent from the original trading sweep.
    sealed class ShiftComparison
    {
        readonly BakeryBusiness s;
        readonly ShiftPolicy policy;
        int resting=-1,breaks,returns,wages,sold,over,misses,sales;
        Duty savedRole=Duty.Automatic;
        int available,longest,prior,lastHint=-1;
        long profit,atTen,atTwenty;
        int lastSign,offers,previews,seenAt=-1,delegations;
        bool reviewing=false,returnHint=false,cover=false,hasMail=false,canDelegate=false;

        public ShiftComparison(BakeryBusiness store,ShiftPolicy plan)
        {
            s=store;
            policy=plan;
        }

        public void Opportunity(int at)
        {
            longest=Math.Max(longest,at-prior);
            prior=at;
        }

        public void Record(int t,int day,int served,int refused,int unhappy,int gross)
        {
            // The last guest leaves before the next day starts. No guest
            // on the new day can have completed within this 50 ms step.
            if (s.Day!=day)
            {
                if (gross!=s.YesterdaySales || s.Served!=0 || s.Missed!=0) throw new Exception("day boundary");
                profit+=s.YesterdayProfit;
                wages+=s.YesterdayWages;
                sales+=s.Sales;
            }
            else
            {
                sold+=s.Served-served;
                over+=s.Report.tooDear-refused;
                misses+=s.Missed-unhappy;
                sales+=s.Sales-gross;
            }
            // Operating profit before the next investment or mission claim.
            if (t==600000) atTen=profit+s.Profit;
            if (t==1200000) atTwenty=profit+s.Profit;
        }

        public void Observe(int t,int total,bool sign,bool post)
        {
            // Record an unanswered invitation only on arrival. A sign
            // comparison counts once a day, when the summary offers it
            // and the forecast differs. These are not player actions.
            if (s.HasLetter && !hasMail)
            {
                Opportunity(t);
                offers++;
            }
            hasMail=s.HasLetter && !post;
            var advice=s.InspectCounter();
            // One chance to transfer a waiting main-oven order. Never
            // count the same offer each time the player checks the till.
            bool offered=advice.Action==Suggestion.Assign && advice.Problem!=Pressure.Price;
            if (offered && !canDelegate)
            {
                Opportunity(t);
                delegations++;
            }
            canDelegate=offered;
            // Only count the first 70% preview following each investment.
            var project=advice.Project;
            int style=project.HasValue ? 0 : s.StyleCost(s.NextStyle);
            if (seenAt!=total && (project.HasValue && project!=FitOut.Tables && s.Project(project.Value).Preview ||
                style>0 && s.Cash>=style*7/10))
            {
                seenAt=total;
                Opportunity(t);
                previews++;
            }
            if (!sign && s.Day!=lastSign && !s.PreviewTomorrow)
            {
                if (advice.Problem==Pressure.Clear && advice.Action!=Suggestion.Send &&
                    s.EstimateBoard(s.MenuSelection).Margin!=s.EstimateSign(s.SuggestSpecial,true).Margin)
                {
                    lastSign=s.Day;
                    Opportunity(t);
                    offers++;
                }
            }
        }

        public void Review(int t,Action<int> decision)
        {
            if (s.Staff==0) return;
            // Inspect only at the player's own cadence. A visible link is
            // an opportunity, not an assignment. Count an episode once.
            int at=s.ShiftReview;
            bool call=resting>=0 && s.RestMs(resting)==0;
            bool till=at>=0 && s.Cashier==at && s.ClerkMatches>0;
            if (call || resting<0 && at>=0)
            {
                if (!reviewing || lastHint!=at || call!=returnHint || till!=cover)
                {
                    Opportunity(t);
                    available++;
                }
                reviewing=true;
                lastHint=at;
                returnHint=call;
                cover=till;
            }
            else reviewing=false;
            if (call)
            {
                if (at!=resting || !s.Assign(resting,savedRole)) throw new Exception("return duty");
                resting=-1;
                returns++;
                decision(t);
            }
            else if (policy!=ShiftPolicy.Keep && resting<0 && at>=0 &&
                !(policy==ShiftPolicy.CoverTill && till))
            {
                savedRole=s.Role(at);
                if (!s.Assign(at,Duty.Rest)) throw new Exception("rest");
                resting=at;
                breaks++;
                decision(t);
            }
        }

        public void Write(TextWriter shifts,string profile,int interval,int last,int maxGap,
            int total,int claims,int postIncome,int day)
        {
            if (returns+(resting<0 ? 0 : 1)!=breaks || available<breaks+returns || total!=3455 ||
                longest>120000 || longest>maxGap || over>misses || s.Wages+wages<0 || atTen<=0 || atTwenty<=0)
                throw new Exception("shift ledger");
            shifts.WriteLine($"{profile}\t{interval}\t{policy}\t{breaks}\t{returns}\t{last}\t{maxGap}\t{wages+s.Wages}\t{sold}\t{over}\t{misses}\t{sales}\t{claims}\t{postIncome}\t{day}\t{available}\t{longest}\t{offers}\t{previews}\t{delegations}\t{atTen}\t{atTwenty}");
        }
    }

    public static void Shifts()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var output=File.CreateText("shifts.tsv");
        output.WriteLine("profile\tcheckMs\tpolicy\tbreaks\treturns\tendMs\tmaxGapMs\twages\tserved\tpriced\tmissed\trevenue\tclaims\ttips\tdays\talerts\tofferGapMs\totherOffers\tpreviews\tdelegations\tprofit10\tprofit20");
        foreach (bool help in new[]{false,true})
            foreach (bool sign in new[]{false,true})
                foreach (int interval in new[]{1000,5000,10000})
                    foreach (bool post in new[]{false,true})
                        foreach (ShiftPolicy policy in Enum.GetValues(typeof(ShiftPolicy)))
                            Ladder(TextWriter.Null,help,sign,interval,post,output,policy);
        Console.WriteLine($"shifts.tsv · {checks:N0} snapshots restored");
    }
}
