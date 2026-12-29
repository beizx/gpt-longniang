using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

sealed class ServiceAccount {
    public string Id=Guid.NewGuid().ToString("N"), Kind, Alias, Key, Extra, Filter, Path, Unit;
    public string Name { get{return string.IsNullOrEmpty(Alias)?UsageApi.Names[Kind]:Alias;} }
}
sealed class ServiceList {
    public List<ServiceAccount> Accounts=new List<ServiceAccount>();
    public string Pinned="";
    static readonly string file=System.IO.Path.Combine(Feed.Local,@"GPTLongniang\services.dat");
    internal static byte[] Seal(ServiceList list){
        var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(list));
        try{return ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);}
        finally{Array.Clear(bytes,0,bytes.Length);}
    }
    internal static ServiceList Unseal(byte[] bytes){
        var data=ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);
        try{return new JavaScriptSerializer().Deserialize<ServiceList>(Encoding.UTF8.GetString(data));}
        finally{Array.Clear(data,0,data.Length);}
    }
    public static ServiceList Load(){return File.Exists(file)?Unseal(File.ReadAllBytes(file)):new ServiceList();}
    public void Save(){
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
        var tmp=file+".tmp";
        File.WriteAllBytes(tmp,Seal(this));
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
    }
}
sealed class UsageResult {
    public string Label,Value,Detail,Error,Usage;
    public string CouponId;
    public double? RemainingFraction;
    public DateTime Time=DateTime.Now;
    public UsageResult(string label,string value,string detail){Label=label;Value=value;Detail=detail;}
    public static UsageResult Fail(string error){return new UsageResult("暂无数据","—",""){Error=error};}
}
sealed class UsageProblem:Exception {public UsageProblem(string text):base(text){}}
static class UsageApi {
    // The legacy Framework compiler otherwise negotiates SSL 3.0 / TLS 1.0.
    static UsageApi(){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
    public static readonly Dictionary<string,string> Names=new Dictionary<string,string>{
        {"ali","阿里云百炼"},{"student","阿里云 · 学生代金券"},{"deep","DeepSeek"},{"kimi","Kimi · 月之暗面"},{"silicon","硅基流动"},
        {"router","OpenRouter"},{"openai","OpenAI API"},{"claude","Anthropic API"},{"xai","xAI · Grok"},
        {"glm","智谱 GLM Coding"},{"zai","Z.ai Coding"},{"custom","自定义 HTTPS"}
    };
    public const string ConsoleUrl="https://bailian.console.aliyun.com/cn-beijing/costing-balance/usage-statistics";
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static readonly string[] AliNames={"百炼","灵积","大模型服务平台","dashscope","model studio","bailian"};
    public static string Hint(string kind){
        switch(kind){
            case "ali":return "中国站 · 需 RAM 只读权限 QueryAccountBalance、DescribeInstanceBill。按账单查本月税前费用，可能延迟。普通 sk- 不支持查账。";
            case "student":return "中国站 · 用 QueryCashCoupons 只读权限查询云工开物 300 元学生券。多张时可填写券 ID 或券号。";
            case "router":return "普通 Key 可查累计用量和密钥限额。管理密钥可查账户剩余积分。";
            case "openai":return "使用组织 Admin Key 查询本月费用（UTC），与 ChatGPT 订阅分开。";
            case "claude":return "使用组织 Admin API Key 查询本月费用（UTC），与 Claude 订阅分开。";
            case "xai":return "使用控制台 Management Key 和 Team ID 查询预付余额。";
            case "glm":case "zai":return "使用对应站点的 Coding Plan 密钥，查询套餐窗口的剩余比例。";
            case "custom":return "仅填可信服务的 HTTPS GET 地址。密钥以 Bearer 发送，不跟随跳转。字段路径可含数组序号，如 data.0.balance。";
            default:return "使用该平台的 API Key 查询账户余额。与网页聊天会员额度分开。";
        }
    }
    public static void Validate(ServiceAccount a){
        if(!Names.ContainsKey(a.Kind))throw new UsageProblem("请选择平台");
        if(string.IsNullOrWhiteSpace(a.Key) || a.Key.Any(c=>c<33 || c>126))throw new UsageProblem("请填写有效密钥");
        bool aliyun=a.Kind=="ali" || a.Kind=="student";
        if(a.Kind=="student" && (a.Key.StartsWith("sk-") || (a.Extra??"").StartsWith("sk-")))
            throw new UsageProblem("请用有代金券查询权限的阿里云 RAM 凭据");
        if(a.Kind=="ali" && (a.Key.StartsWith("sk-") || (a.Extra??"").StartsWith("sk-") || (a.Filter??"").StartsWith("sk-")))
            throw new UsageProblem("请用 RAM 凭据，sk- 请点「百炼用量页」查看");
        if(aliyun && !Regex.IsMatch(a.Extra??"",@"^[a-zA-Z0-9]{8,80}$"))throw new UsageProblem("请填写 AccessKey ID");
        if(a.Kind=="xai" && !Regex.IsMatch(a.Extra??"",@"^[a-zA-Z0-9_-]+$"))throw new UsageProblem("请填写 Team ID");
        if(a.Kind=="custom"){
            Uri uri;
            if(!Uri.TryCreate(a.Extra,UriKind.Absolute,out uri) || uri.Scheme!="https" || uri.IsLoopback ||
               uri.UserInfo!="" || uri.Fragment!="" || uri.Query!="" || uri.HostNameType!=UriHostNameType.Dns)
                throw new UsageProblem("请用 HTTPS 域名地址，勿含凭据或查询串");
            if(!Regex.IsMatch(a.Path??"",@"^[\w-]+(\.[\w-]+)*$"))throw new UsageProblem("请填写 JSON 数值路径");
        }
    }
    internal static object Field(object item,string path){
        foreach(string part in path.Split('.')){
            var dict=item as IDictionary<string,object>;
            var array=item as IList;int n;
            if(dict!=null){if(!dict.TryGetValue(part,out item))return null;}
            else if(array!=null && int.TryParse(part,out n) && n>=0 && n<array.Count)item=array[n];
            else return null;
        }
        return item;
    }
    static string Str(object item,string path){return Convert.ToString(Field(item,path),Inv);}
    static decimal Num(object value){
        decimal n;
        if(!decimal.TryParse(Convert.ToString(value,Inv),NumberStyles.Float|NumberStyles.AllowThousands,Inv,out n))
            throw new UsageProblem("未找到数值，请检查权限或返回字段");
        return n;
    }
    static string F(decimal n){return n.ToString("#,0.00####",Inv);}
    static string Money(decimal n,string currency){
        return currency=="CNY"?"¥"+F(n):currency=="USD"?"$"+F(n):F(n)+" "+currency;
    }
    internal static object Json(string text){return new JavaScriptSerializer{MaxJsonLength=4194304}.DeserializeObject(text);}
    static object Read(HttpWebRequest request){
        request.AllowAutoRedirect=false;
        request.Timeout=12000;request.ReadWriteTimeout=12000;
        request.Accept="application/json";request.UserAgent="GPTLongniang/1.3";
        request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        try{
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK)throw new UsageProblem("接口未返回成功，已拒绝跳转");
                using(var reader=new StreamReader(response.GetResponseStream())){
                    var buf=new char[8192];int read;
                    var content=new StringBuilder();
                    while((read=reader.Read(buf,0,buf.Length))>0){
                        if(content.Length+read>4194304)throw new UsageProblem("返回数据过大");
                        content.Append(buf,0,read);
                    }
                    return Json(content.ToString());
                }
            }
        }catch(WebException e){
            using(var response=e.Response as HttpWebResponse){
                if(e.Status==WebExceptionStatus.SecureChannelFailure || e.Status==WebExceptionStatus.TrustFailure)
                    throw new UsageProblem("安全连接失败，请检查系统时间与证书");
                if(response==null)throw new UsageProblem("连接失败，请检查网络后重试");
                int code=(int)response.StatusCode;
                throw new UsageProblem(code==401 || code==403?"认证失败，请检查密钥、站点与权限":
                    code==429?"请求频繁，请稍后再试":"查询失败 · HTTP "+code);
            }
        }
    }
    static object Get(ServiceAccount a,string url){
        var request=WebRequest.CreateHttp(url);
        if(a.Kind=="claude"){request.Headers["x-api-key"]=a.Key;request.Headers["anthropic-version"]="2023-06-01";}
        else request.Headers["Authorization"]="Bearer "+a.Key;
        return Read(request);
    }
    static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
    // Alibaba Cloud OpenAPI V3. The RAM secret never leaves this process.
    static HttpWebRequest Sign(ServiceAccount a,string action,SortedDictionary<string,string> args){
        const string host="business.aliyuncs.com";
        var query=string.Join("&",args.Select(x=>x.Key+"="+Uri.EscapeDataString(x.Value)));
        var request=WebRequest.CreateHttp("https://"+host+"/"+(query.Length>0?"?"+query:""));
        request.Method="POST";request.ContentLength=0;
        var headers=new SortedDictionary<string,string>(StringComparer.Ordinal){
            {"host",host},{"x-acs-action",action},{"x-acs-version","2017-12-14"},
            {"x-acs-date",DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",Inv)},
            {"x-acs-signature-nonce",Guid.NewGuid().ToString("N")}
        };
        using(var sha=SHA256.Create()){
            string hash=Hex(sha.ComputeHash(new byte[0]));
            headers.Add("x-acs-content-sha256",hash);
            foreach(var h in headers)if(h.Key!="host")request.Headers[h.Key]=h.Value;
            var keys=string.Join(";",headers.Keys);
            var canonical="POST\n/\n"+query+"\n"+string.Concat(headers.Select(h=>h.Key+":"+h.Value+"\n"))+"\n"+keys+"\n"+hash;
            const string algorithm="ACS3-HMAC-SHA256";
            string input=algorithm+"\n"+Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(canonical)));
            using(var mac=new HMACSHA256(Encoding.UTF8.GetBytes(a.Key))){
                var sig=Hex(mac.ComputeHash(Encoding.UTF8.GetBytes(input)));
                request.Headers["Authorization"]=algorithm+" Credential="+a.Extra+",SignedHeaders="+keys+",Signature="+sig;
            }
        }
        return request;
    }
    static object AliCall(ServiceAccount a,string action,SortedDictionary<string,string> args){
        object result=Read(Sign(a,action,args));
        if(!object.Equals(Field(result,"Success"),true) || Field(result,"Data")==null)
            throw new UsageProblem("请检查 RAM 账单权限和地域");
        return Field(result,"Data");
    }
    internal static UsageResult StudentCoupon(ServiceAccount a,object data){
        var rows=Field(data,"CashCoupon") as IList;
        object match=null;
        if(rows!=null)foreach(var row in rows){
            string desc=Str(row,"Description");
            if(!desc.Contains("学生") || !desc.Contains("云工开物") || Num(Field(row,"NominalValue"))!=300m)continue;
            if(!string.IsNullOrEmpty(a.Filter) && a.Filter!=Str(row,"CashCouponId") && a.Filter!=Str(row,"CashCouponNo"))continue;
            if(Str(row,"Status")!="Available")continue;
            if(match!=null)throw new UsageProblem("找到多张学生券，请填写券 ID 或券号");
            match=row;
        }
        if(match==null)throw new UsageProblem("未找到有效的 300 元学生券，请核对券号与有效期");
        string id=Str(match,"CashCouponId");
        if(id=="")id=Str(match,"CashCouponNo");
        if(id=="")throw new UsageProblem("未返回券 ID，无法绑定学生券");
        DateTimeOffset expires;
        if(!DateTimeOffset.TryParse(Str(match,"ExpiryTime"),Inv,DateTimeStyles.AssumeUniversal,out expires))
            throw new UsageProblem("未能读取学生券有效期");
        if(expires<=DateTimeOffset.UtcNow)throw new UsageProblem("这张学生券已到期");
        decimal left=Num(Field(match,"Balance")),total=Num(Field(match,"NominalValue"));
        if(left<0 || left>total)throw new UsageProblem("学生券余额异常，请核对控制台");
        return new UsageResult("学生券剩余  ·  "+(100*left/total).ToString("0.##",Inv)+"%",Money(left,"CNY"),
            "已用 "+Money(total-left,"CNY")+"   /   面值 "+Money(total,"CNY")){
            CouponId=id,RemainingFraction=(double)(left/total),
            Usage=expires.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd HH:mm",Inv)+" 到期（北京时间）"
        };
    }
    internal static bool MatchBill(object row,string filter){
        string product=(Str(row,"ProductName")+" "+Str(row,"ProductCode")+" "+Str(row,"ProductDetail")).ToLowerInvariant();
        if(!AliNames.Any(x=>product.Contains(x)))return false;
        return string.IsNullOrEmpty(filter) || Str(row,"InstanceID").Split(';')[0].Trim()==filter;
    }
    internal static UsageResult Alibaba(ServiceAccount a,Func<ServiceAccount,string,SortedDictionary<string,string>,object> call){
        string balance=null,problem=null,bill=null;
        var usage=new Dictionary<string,decimal>(StringComparer.OrdinalIgnoreCase);
        try{
            var data=call(a,"QueryAccountBalance",new SortedDictionary<string,string>());
            balance=Money(Num(Field(data,"AvailableAmount")),Str(data,"Currency"));
        }catch(UsageProblem e){problem=e.Message;}
        try{
            var args=new SortedDictionary<string,string>(StringComparer.Ordinal){
                {"BillingCycle",DateTime.UtcNow.AddHours(8).ToString("yyyy-MM",Inv)},{"Granularity","MONTHLY"},{"IsBillingItem","true"},{"MaxResults","300"}
            };
            decimal sum=0;int count=0;string currency=null;
            for(int i=0;i<20;i++){
                var data=call(a,"DescribeInstanceBill",args);
                var rows=Field(data,"Items") as IList;
                if(rows==null)throw new UsageProblem("账单明细不可用");
                foreach(var row in rows){
                    if(!MatchBill(row,a.Filter))continue;
                    var unit=Str(row,"Currency");
                    if(currency!=null && currency!=unit)throw new UsageProblem("账单有多币种，请查看控制台");
                    currency=unit;sum+=Num(Field(row,"PretaxAmount"));count++;
                    string meter=Str(row,"UsageUnit").Trim();decimal value,total;
                    if(meter!="" && meter!="-" && decimal.TryParse(Str(row,"Usage"),NumberStyles.Number,Inv,out value)){
                        usage.TryGetValue(meter,out total);usage[meter]=total+value;
                    }
                }
                string token=Str(data,"NextToken");
                if(string.IsNullOrEmpty(token))break;
                if(i==19)throw new UsageProblem("账单过多，未汇总");
                args["NextToken"]=token;
            }
            if(count>0)bill=Money(sum,currency);
            else problem="暂无匹配账单，可能延迟";
        }catch(UsageProblem e){problem=e.Message;}
        var scope=string.IsNullOrEmpty(a.Filter)?"百炼本月税前":"此 Key 本月税前";
        if(bill!=null){
            var r=new UsageResult(scope,bill,balance==null?"云账户余额不可用":"云账户可用 "+balance);
            if(usage.Count>0)r.Usage="账单用量  "+string.Join("  ·  ",usage.Select(x=>x.Value.ToString("#,0.######",Inv)+" "+x.Key));
            return r;
        }
        if(balance!=null)return new UsageResult("云账户可用余额",balance,scope+" · "+problem);
        throw new UsageProblem(problem??"无法取得账单或余额");
    }
    internal static UsageResult Costs(ServiceAccount a,Func<ServiceAccount,string,object> get){
        bool claude=a.Kind=="claude";
        DateTime now=DateTime.UtcNow;
        var start=new DateTime(now.Year,now.Month,1,0,0,0,DateTimeKind.Utc);
        string url=claude?"https://api.anthropic.com/v1/organizations/cost_report?starting_at="+Uri.EscapeDataString(start.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",Inv))+"&limit=31":
            "https://api.openai.com/v1/organization/costs?limit=31&start_time="+(long)(start-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds;
        string page="";decimal dollars=0;
        for(int i=0;i<10;i++){
            var data=get(a,url+page);
            var buckets=Field(data,"data") as IList;
            if(buckets==null || buckets.Count==0)throw new UsageProblem("本月暂无费用数据");
            foreach(var bucket in buckets){
                var rows=Field(bucket,"results") as IList;
                if(rows==null)throw new UsageProblem("费用格式不可用");
                foreach(var row in rows){
                    string currency=Str(row,claude?"currency":"amount.currency");
                    if(currency!="" && currency.ToLowerInvariant()!="usd")throw new UsageProblem("账单为非美元货币");
                    dollars+=claude?Num(Field(row,"amount"))/100:Num(Field(row,"amount.value"));
                }
            }
            if(!object.Equals(Field(data,"has_more"),true))return new UsageResult("本月组织费用",Money(dollars,"USD"),"UTC 自然月 · 账单可能延迟");
            string next=Str(data,"next_page");
            if(next=="")break;
            page="&page="+Uri.EscapeDataString(next);
        }
        throw new UsageProblem("费用分页未完成");
    }
    internal static UsageResult Parse(ServiceAccount a,object data){
        switch(a.Kind){
            case "deep":{
                var items=Field(data,"balance_infos") as IList;
                if(items==null || items.Count==0)throw new UsageProblem("没有可用的余额记录");
                string[] amounts=items.Cast<object>().Select(x=>Money(Num(Field(x,"total_balance")),Str(x,"currency"))).ToArray();
                return new UsageResult("可用余额",amounts[0],amounts.Length>1?string.Join(" · ",amounts.Skip(1)):"含赠送余额");
            }
            case "kimi":case "silicon":{
                string path=a.Kind=="kimi"?"data.available_balance":"data.totalBalance";
                return new UsageResult("账户余额",Money(Num(Field(data,path)),"CNY"),"中国站 · 含赠送余额");
            }
            case "router":{
                if(Field(data,"data.total_credits")!=null){
                    decimal used=Num(Field(data,"data.total_usage"));
                    return new UsageResult("账户剩余积分",Money(Num(Field(data,"data.total_credits"))-used,"USD"),"已用 "+Money(used,"USD"));
                }
                var remaining=Field(data,"data.limit_remaining");
                string usage=Money(Num(Field(data,"data.usage")),"USD");
                return remaining==null?new UsageResult("密钥已用",usage,"未设置密钥限额"):
                    new UsageResult("密钥剩余额度",Money(Num(remaining),"USD"),"已用 "+usage);
            }
            case "xai":return new UsageResult("预付余额",Money(Math.Abs(Num(Field(data,"total.val")))/100,"USD"),"团队预付费账户");
            case "zai":case "glm":{
                var rows=Field(data,"data.limits") as IList;
                if(rows!=null)foreach(var row in rows)if(Str(row,"type")=="TOKENS_LIMIT"){
                    var percent=Num(Field(row,"percentage"));
                    if(percent<0 || percent>100)break;
                    return new UsageResult("套餐剩余",(100-percent).ToString("0.##",Inv)+"%","当前窗口已用 "+percent+"%");
                }
                throw new UsageProblem("未找到 Coding Plan 套餐");
            }
            case "custom":return new UsageResult(a.Filter=="used"?"已用量":"剩余额度",Num(Field(data,a.Path)).ToString("#,0.######",Inv)+" "+a.Unit,new Uri(a.Extra).Host);
        }
        throw new UsageProblem("不支持的平台");
    }
    public static UsageResult Fetch(ServiceAccount a){
        try{
            Validate(a);
            string url;
            switch(a.Kind){
                case "ali":return Alibaba(a,AliCall);
                case "student":return StudentCoupon(a,AliCall(a,"QueryCashCoupons",
                    new SortedDictionary<string,string>{{"EffectiveOrNot","true"}}));
                case "claude":case "openai":return Costs(a,Get);
                case "deep":url="https://api.deepseek.com/user/balance";break;
                case "kimi":url="https://api.moonshot.cn/v1/users/me/balance";break;
                case "silicon":url="https://api.siliconflow.cn/v1/user/info";break;
                case "router":
                    try{return Parse(a,Get(a,"https://openrouter.ai/api/v1/credits"));}
                    catch(UsageProblem){url="https://openrouter.ai/api/v1/key";break;}
                case "xai":url="https://management-api.x.ai/v1/billing/teams/"+a.Extra+"/prepaid/balance";break;
                case "glm":url="https://open.bigmodel.cn/api/monitor/usage/quota/limit";break;
                case "zai":url="https://api.z.ai/api/monitor/usage/quota/limit";break;
                case "custom":url=a.Extra;break;
                default:throw new UsageProblem("未知平台");
            }
            return Parse(a,Get(a,url));
        }catch(UsageProblem e){return UsageResult.Fail(e.Message);}
        catch(Exception){return UsageResult.Fail("查询失败，请检查平台与返回格式");}
    }
}
