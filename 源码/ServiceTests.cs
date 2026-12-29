using System;
using System.Linq;
using System.Text;

sealed partial class Pet {
    static void Require(bool pass,string field){if(!pass)throw new Exception(field);}
    static void TestServices(){
        var a=new ServiceAccount{Kind="ali",Extra="LTAIEXAMPLE",Key="not-a-real-credential",Filter="key1"};
        UsageApi.Validate(a);
        var list=new ServiceList();
        list.Accounts.Add(a);list.Pinned=a.Id;
        var bytes=ServiceList.Seal(list);
        Require(!Encoding.UTF8.GetString(bytes).Contains(a.Key) && ServiceList.Unseal(bytes).Accounts.Single().Key==a.Key,"DPAPI");
        object row=UsageApi.Json(@"{""ProductName"":""大模型服务平台百炼"",""InstanceID"":""key1;workspace;model;input""}");
        Require(UsageApi.MatchBill(row,a.Filter) && !UsageApi.MatchBill(row,"key") && !UsageApi.MatchBill(UsageApi.Json(@"{""ProductName"":""ECS""}"),""),"bill filter");
        int pages=0;
        var ali=UsageApi.Alibaba(a,(account,action,args)=>{
            if(action=="QueryAccountBalance")return UsageApi.Json(@"{""AvailableAmount"":""1,234.56"",""Currency"":""CNY""}");
            Require(args["IsBillingItem"]=="true","bill details");
            if(++pages==1)return UsageApi.Json(@"{""NextToken"":""more"",""Items"":[{""ProductName"":""百炼"",""InstanceID"":""key2;other"",""PretaxAmount"":99}]}");
            Require(args["NextToken"]=="more","pagination");
            return UsageApi.Json(@"{""Items"":[{""ProductName"":""百炼"",""InstanceID"":""key1;w"",""Currency"":""CNY"",""PretaxAmount"":3.5,""Usage"":""1300"",""UsageUnit"":""tokens""}]}");
        });
        Require(ali.Value=="¥3.50" && ali.Detail.Contains("1,234.56") && ali.Usage.Contains("1,300"),"ali charge");
        var fallback=UsageApi.Alibaba(a,(account,action,args)=>UsageApi.Json(action=="QueryAccountBalance"?
            @"{""AvailableAmount"":""2.55"",""Currency"":""CNY""}":@"{""Items"":[]}"));
        Require(fallback.Label=="云账户可用余额" && fallback.Value=="¥2.55","no matching bill");
        var student=new ServiceAccount{Kind="student",Extra=a.Extra,Key=a.Key};
        string voucher=@"{""CashCouponId"":123,""CashCouponNo"":""Q-test"",""Description"":""云工开物学生专属代金券"",""Status"":""Available"",""ExpiryTime"":""2099-01-01T18:00:00Z"",""NominalValue"":""300.00"",""Balance"":""225.00""}";
        Func<string,UsageResult> coupons=items=>UsageApi.StudentCoupon(student,UsageApi.Json(@"{""CashCoupon"":["+items+"]}"));
        var coupon=coupons(voucher+","+voucher.Replace("学生","企业"));
        Require(coupon.CouponId=="123" && coupon.Value=="¥225.00" && coupon.RemainingFraction==.75 &&
            coupon.Detail.Contains("75.00") && coupon.Usage.Contains("2099-01-02 02:00"),"student coupon");
        string second=voucher.Replace("123","456").Replace("Q-test","Q-other");
        foreach(var invalid in new[]{"",voucher+","+second,voucher.Replace("Available","Cancelled"),voucher.Replace("2099","2000"),
            voucher.Replace("300.00","100.00"),voucher.Replace("225.00","301.00"),voucher.Replace("Balance","Invalid")}){
            bool blocked=false;
            try{coupons(invalid);}catch(UsageProblem){blocked=true;}
            Require(blocked,"invalid or ambiguous voucher");
        }
        student.Filter="Q-test";
        Require(coupons(second+","+voucher).CouponId=="123","coupon number");
        student.Filter="123";
        Require(coupons(voucher.Replace("225.00","0.00")).Value=="¥0.00","empty coupon");
        bool switched=false;
        try{coupons(second);switched=true;}catch(UsageProblem){}
        Require(!switched,"bound voucher");
        a.Kind="openai";
        var cost=UsageApi.Costs(a,(account,url)=>UsageApi.Json(@"{""data"":[{""results"":[{""amount"":{""value"":1.75,""currency"":""usd""}}]}]}"));
        Require(cost.Value=="$1.75","OpenAI costs");
        a.Kind="claude";
        cost=UsageApi.Costs(a,(account,url)=>UsageApi.Json(@"{""data"":[{""results"":[{""amount"":""175"",""currency"":""USD""}]}]}"));
        Require(cost.Value=="$1.75","Anthropic cents");
        a.Kind="ali";
        a.Key="sk-example";Require(UsageApi.Fetch(a).Error!=null,"wrong credential");
        foreach(var pair in new[]{
            new[]{"deep",@"{""balance_infos"":[{""currency"":""CNY"",""total_balance"":""12.32""}]}","¥12.32"},
            new[]{"kimi",@"{""data"":{""available_balance"":0}}","¥0.00"},
            new[]{"silicon",@"{""data"":{""totalBalance"":""2.5""}}","¥2.50"},
            new[]{"router",@"{""data"":{""total_credits"":10,""total_usage"":4}}","$6.00"},
            new[]{"router",@"{""data"":{""usage"":4,""limit_remaining"":0}}","$0.00"},
            new[]{"xai",@"{""total"":{""val"":""-765""}}","$7.65"},
            new[]{"glm",@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""percentage"":25}]}}","75%"},
            new[]{"custom",@"{""data"":[{""used"":42}]}","42 tokens"}
        }){
            a.Kind=pair[0];a.Path="data.0.used";a.Unit="tokens";a.Extra="https://example.org/billing";
            Require(UsageApi.Parse(a,UsageApi.Json(pair[1])).Value==pair[2],pair[0]);
        }
        foreach(var invalid in new[]{"http://example.org","https://user@example.org","https://localhost","https://example.org/?token=test"}){
            a.Extra=invalid;bool blocked=false;
            try{UsageApi.Validate(a);}catch(UsageProblem){blocked=true;}
            Require(blocked,"invalid URL");
        }
        bool missing=false;
        try{UsageApi.Parse(a,UsageApi.Json("{}"));}catch(UsageProblem){missing=true;}
        Require(missing,"missing data");
    }
}
