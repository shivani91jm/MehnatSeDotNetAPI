using Microsoft.Data.SqlClient;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class IntegrationEndpoints
{
    public static void Map(WebApplication app, IConfiguration config, IHttpClientFactory clients)
    {
        app.MapPost("/api/create_order.php", (Func<HttpContext, Task<IResult>>)(c => CreateOrder(c,config,clients))).Accepts<CreateOrderBody>("application/json");
        app.MapPost("/api/course/payment_status.php", (Func<HttpContext, Task<IResult>>)(c => VerifyPayment(c,config,clients))).Accepts<PaymentVerifyBody>("application/json");
        app.MapPost("/api/course/verify_payment.php", (Func<HttpContext, Task<IResult>>)(c => VerifyPayment(c,config,clients))).Accepts<PaymentVerifyBody>("application/json");
        app.MapPost("/api/course/create_bulk_order.php", (Func<HttpContext, Task<IResult>>)(c => CreateBulkOrder(c,config,clients))).Accepts<BulkOrderBody>("application/json");
        app.MapPost("/api/course/bulk_payment_status.php", (Func<HttpContext, Task<IResult>>)(c => VerifyBulk(c,config,clients))).Accepts<BulkVerifyBody>("application/json");
        app.MapPost("/api/livekit/token.php", (Func<HttpContext, Task<IResult>>)(c => LiveKitToken(c,config))).Accepts<LiveKitTokenBody>("application/json").Accepts<LiveKitTokenBody>("application/x-www-form-urlencoded");
        app.MapPost("/api/livekit/generate_egress_token.php", (Func<HttpContext, IResult>)(c => EgressToken(c,config)));
        app.MapPost("/api/livekit/start_egress.php", (Func<HttpContext, Task<IResult>>)(c => StartEgress(c,config,clients))).Accepts<EgressStartBody>("application/json").Accepts<EgressStartBody>("application/x-www-form-urlencoded");
        app.MapPost("/api/livekit/stop_egress.php", (Func<HttpContext, Task<IResult>>)(c => StopEgress(c,config,clients))).Accepts<EgressStopBody>("application/json").Accepts<EgressStopBody>("application/x-www-form-urlencoded");
    }

    private static string Required(IConfiguration c,string key,string env)
        => Db.Config(c,key,env) is {Length:>0} v ? v : throw new InvalidOperationException($"Server configuration missing: {key}");
    private static decimal Price(object? raw) => decimal.TryParse(Convert.ToString(raw),System.Globalization.NumberStyles.Any,System.Globalization.CultureInfo.InvariantCulture,out var p)?p:0m;
    private static string Basic(string id,string secret)=>Convert.ToBase64String(Encoding.UTF8.GetBytes(id+":"+secret));
    private static async Task<JsonDocument> Body(HttpRequest r)=>await Db.RequestJson(r);

    private static async Task<IResult> CreateOrder(HttpContext ctx,IConfiguration cfg,IHttpClientFactory factory)
    {
        using var j=await Body(ctx.Request);var uid=Db.I(j.RootElement,"user_id");var cid=Db.I(j.RootElement,"course_id");
        var auth=await AuthEndpoints.RequireUser(ctx,cfg);if(auth is null||auth.Value.Id!=uid)return Results.Json(new{success=false,message="Unauthorized"},statusCode:401);
        if(uid<=0||cid<=0)return Results.BadRequest(new{success=false,message="Invalid user or course"});
        try{
            var key=Required(cfg,"Razorpay:KeyId","RAZORPAY_KEY_ID");var secret=Required(cfg,"Razorpay:KeySecret","RAZORPAY_KEY_SECRET");
            await using var db=await Db.OpenAsync();
            await using var courseCmd=new SqlCommand("SELECT TOP 1 id,price,status FROM dbo.courses WHERE id=@id",db);Db.Add(courseCmd,"@id",cid);var course=await Db.Row(courseCmd);
            if(course is null||Convert.ToString(course["status"])!="active")return Results.BadRequest(new{success=false,message="Course is unavailable"});
            var subtotal=Price(course["price"]);if(subtotal<=0)return Results.BadRequest(new{success=false,message="Invalid course price"});
            await using var enroll=new SqlCommand("SELECT TOP 1 id FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c AND purchase_status=N'paid' AND (expires_at IS NULL OR expires_at>SYSUTCDATETIME())",db);
            Db.Add(enroll,"@u",uid);Db.Add(enroll,"@c",cid);if(await enroll.ExecuteScalarAsync() is not null)return Results.Conflict(new{success=false,message="Course already purchased"});
            var paise=(long)Math.Round(subtotal*1.05m*100m,MidpointRounding.AwayFromZero);
            if(j.RootElement.TryGetProperty("amount",out var expected)&&long.TryParse(expected.ToString(),out var hint)&&hint>0&&hint!=paise)
                return Results.BadRequest(new{success=false,message="Checkout amount mismatch",expected_amount=paise});
            var order=await RazorpayOrder(factory,key,secret,paise,$"course_{cid}_{uid}");
            await using var save=new SqlCommand("INSERT dbo.payments(user_id,course_id,order_id,payment_status,created_at) VALUES(@u,@c,@o,N'pending',SYSUTCDATETIME())",db);
            Db.Add(save,"@u",uid);Db.Add(save,"@c",cid);Db.Add(save,"@o",order.GetProperty("id").GetString());await save.ExecuteNonQueryAsync();
            return Results.Ok(new{success=true,key_id=key,order_id=order.GetProperty("id").GetString(),amount=paise,currency="INR"});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Create Razorpay order failed");}
    }

    private static async Task<IResult> VerifyPayment(HttpContext ctx,IConfiguration cfg,IHttpClientFactory factory)
    {
        using var j=await Body(ctx.Request);var uid=Db.I(j.RootElement,"user_id");var cid=Db.I(j.RootElement,"course_id");
        var auth=await AuthEndpoints.RequireUser(ctx,cfg);if(auth is null||auth.Value.Id!=uid)return Results.Json(new{success=false,message="Unauthorized"},statusCode:401);
        var order=Db.S(j.RootElement,"order_id");var payment=Db.S(j.RootElement,"payment_id");var signature=Db.S(j.RootElement,"signature");var status=Db.S(j.RootElement,"status");
        if(uid<=0||cid<=0||order.Length==0||status.Length==0)return Results.BadRequest(new{success=false,message="Required fields missing"});
        try{
            var key=Required(cfg,"Razorpay:KeyId","RAZORPAY_KEY_ID");var secret=Required(cfg,"Razorpay:KeySecret","RAZORPAY_KEY_SECRET");
            await using var db=await Db.OpenAsync();
            await using var pending=new SqlCommand("SELECT TOP 1 id FROM dbo.payments WHERE user_id=@u AND course_id=@c AND order_id=@o",db);
            Db.Add(pending,"@u",uid);Db.Add(pending,"@c",cid);Db.Add(pending,"@o",order);var paymentRow=await pending.ExecuteScalarAsync();
            if(paymentRow is null)return Results.BadRequest(new{success=false,message="Order not found for this user/course"});
            if(status=="failed"){await using var fail=new SqlCommand("UPDATE dbo.payments SET payment_status=N'failed',payment_id=@p WHERE order_id=@o",db);Db.Add(fail,"@p",payment);Db.Add(fail,"@o",order);await fail.ExecuteNonQueryAsync();return Results.Ok(new{success=true,payment_status="failed",message="Payment failed"});}
            if(status!="success"||payment.Length==0||signature.Length==0)return Results.BadRequest(new{success=false,message="Payment ID or signature missing"});
            if(!ValidSignature(order,payment,signature,secret))return Results.Json(new{success=false,payment_status="failed",message="Invalid Razorpay signature"},statusCode:400);
            var rp=await RazorpayPayment(factory,key,secret,payment);
            if(rp.GetProperty("order_id").GetString()!=order||rp.GetProperty("status").GetString()!="captured")return Results.BadRequest(new{success=false,message="Razorpay payment is not captured for this order"});
            var actual=rp.GetProperty("amount").GetInt64();
            await using var courseCmd=new SqlCommand("SELECT TOP 1 price,duration_days FROM dbo.courses WHERE id=@c AND status=N'active'",db);Db.Add(courseCmd,"@c",cid);var course=await Db.Row(courseCmd);
            if(course is null)return Results.BadRequest(new{success=false,message="Course unavailable"});
            var expected=(long)Math.Round(Price(course["price"])*1.05m*100m,MidpointRounding.AwayFromZero);if(actual!=expected)return Results.BadRequest(new{success=false,message="Captured amount mismatch"});
            await using var tx=(SqlTransaction)await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            await using(var upd=new SqlCommand("UPDATE dbo.payments SET payment_status=N'paid',payment_id=@p WHERE order_id=@o AND user_id=@u AND course_id=@c",db,tx)){Db.Add(upd,"@p",payment);Db.Add(upd,"@o",order);Db.Add(upd,"@u",uid);Db.Add(upd,"@c",cid);await upd.ExecuteNonQueryAsync();}
            var duration=Math.Max(1,Convert.ToInt32(course["duration_days"]));await using(var existing=new SqlCommand("SELECT TOP 1 id FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c ORDER BY id DESC",db,tx)){Db.Add(existing,"@u",uid);Db.Add(existing,"@c",cid);var id=await existing.ExecuteScalarAsync();if(id is null){await using var ins=new SqlCommand(@"INSERT dbo.course_enrollments(user_id,course_id,purchase_status,purchased_at,start_at,expires_at,created_at,updated_at) VALUES(@u,@c,N'paid',SYSUTCDATETIME(),SYSUTCDATETIME(),DATEADD(day,@d,SYSUTCDATETIME()),SYSUTCDATETIME(),SYSUTCDATETIME())",db,tx);Db.Add(ins,"@u",uid);Db.Add(ins,"@c",cid);Db.Add(ins,"@d",duration);await ins.ExecuteNonQueryAsync();}else{await using var upd=new SqlCommand(@"UPDATE dbo.course_enrollments SET purchase_status=N'paid',purchased_at=SYSUTCDATETIME(),start_at=SYSUTCDATETIME(),expires_at=DATEADD(day,@d,SYSUTCDATETIME()),updated_at=SYSUTCDATETIME() WHERE id=@id",db,tx);Db.Add(upd,"@d",duration);Db.Add(upd,"@id",id);await upd.ExecuteNonQueryAsync();}}
            await tx.CommitAsync();return Results.Ok(new{success=true,verified=true,payment_status="paid",enrolled=true,order_id=order,payment_id=payment,message="Payment verified and course activated"});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Verify payment failed");}
    }

    private static async Task<IResult> CreateBulkOrder(HttpContext ctx,IConfiguration cfg,IHttpClientFactory factory)
    {
        using var j=await Body(ctx.Request);var uid=Db.I(j.RootElement,"user_id");var ids=Db.IntList(j.RootElement,"course_ids").Distinct().ToList();
        if(uid<=0||ids.Count==0||ids.Count>30)return Results.BadRequest(new{success=false,message="Valid user_id and course_ids are required"});
        if(Db.S(j.RootElement,"coupon_code").Length>0)return Results.BadRequest(new{success=false,message="Coupon codes are not configured on this server"});
        try{
            var auth=await AuthEndpoints.RequireUser(ctx,cfg);if(auth is null||auth.Value.Id!=uid)return Results.Json(new{success=false,message="Unauthorized"},statusCode:401);
            var key=Required(cfg,"Razorpay:KeyId","RAZORPAY_KEY_ID");var secret=Required(cfg,"Razorpay:KeySecret","RAZORPAY_KEY_SECRET");
            await using var db=await Db.OpenAsync();decimal subtotal=0;
            foreach(var id in ids){await using var c=new SqlCommand("SELECT TOP 1 price,status FROM dbo.courses WHERE id=@id",db);Db.Add(c,"@id",id);var row=await Db.Row(c);if(row is null||Convert.ToString(row["status"])!="active")return Results.BadRequest(new{success=false,message=$"Course {id} unavailable"});subtotal+=Price(row["price"]);await using var e=new SqlCommand("SELECT TOP 1 id FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c AND purchase_status=N'paid' AND (expires_at IS NULL OR expires_at>SYSUTCDATETIME())",db);Db.Add(e,"@u",uid);Db.Add(e,"@c",id);if(await e.ExecuteScalarAsync() is not null)return Results.Conflict(new{success=false,message=$"Course {id} already purchased"});}
            var amount=(long)Math.Round(subtotal*1.05m*100m,MidpointRounding.AwayFromZero);var order=await RazorpayOrder(factory,key,secret,amount,"bulk_"+uid+"_"+DateTimeOffset.UtcNow.ToUnixTimeSeconds());var orderId=order.GetProperty("id").GetString()!;
            await using var save=new SqlCommand("INSERT dbo.bulk_orders(user_id,order_id,course_ids_json,amount_paise,currency,payment_status,created_at) VALUES(@u,@o,@ids,@a,N'INR',N'pending',SYSUTCDATETIME())",db);Db.Add(save,"@u",uid);Db.Add(save,"@o",orderId);Db.Add(save,"@ids",JsonSerializer.Serialize(ids));Db.Add(save,"@a",amount);await save.ExecuteNonQueryAsync();
            return Results.Ok(new{success=true,key_id=key,order_id=orderId,amount,discount_amount=0,currency="INR"});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Create bulk order failed");}
    }

    private static async Task<IResult> VerifyBulk(HttpContext ctx,IConfiguration cfg,IHttpClientFactory factory)
    {
        using var j=await Body(ctx.Request);var uid=Db.I(j.RootElement,"user_id");var order=Db.S(j.RootElement,"order_id");var payment=Db.S(j.RootElement,"payment_id");var signature=Db.S(j.RootElement,"signature");var status=Db.S(j.RootElement,"status");
        if(uid<=0||order.Length==0||status!="success"||payment.Length==0||signature.Length==0)return Results.BadRequest(new{success=false,message="Required fields missing"});
        try{
            var auth=await AuthEndpoints.RequireUser(ctx,cfg);if(auth is null||auth.Value.Id!=uid)return Results.Json(new{success=false,message="Unauthorized"},statusCode:401);
            var key=Required(cfg,"Razorpay:KeyId","RAZORPAY_KEY_ID");var secret=Required(cfg,"Razorpay:KeySecret","RAZORPAY_KEY_SECRET");if(!ValidSignature(order,payment,signature,secret))return Results.BadRequest(new{success=false,message="Invalid Razorpay signature"});
            var rp=await RazorpayPayment(factory,key,secret,payment);if(rp.GetProperty("order_id").GetString()!=order||rp.GetProperty("status").GetString()!="captured")return Results.BadRequest(new{success=false,message="Payment not captured"});
            await using var db=await Db.OpenAsync();await using var get=new SqlCommand("SELECT TOP 1 id,course_ids_json,amount_paise,payment_status FROM dbo.bulk_orders WHERE user_id=@u AND order_id=@o",db);Db.Add(get,"@u",uid);Db.Add(get,"@o",order);var row=await Db.Row(get);if(row is null)return Results.BadRequest(new{success=false,message="Bulk order not found"});
            if(Convert.ToString(row["payment_status"])=="paid")return Results.Ok(new{success=true,verified=true,message="Payment already verified"});
            var amount=Convert.ToInt64(row["amount_paise"]);if(rp.GetProperty("amount").GetInt64()!=amount)return Results.BadRequest(new{success=false,message="Captured amount mismatch"});
            var ids=JsonSerializer.Deserialize<List<int>>(Convert.ToString(row["course_ids_json"])??"[]")??new();var submitted=Db.IntList(j.RootElement,"course_ids").Distinct().Order().ToArray();if(submitted.Length>0&&!ids.Order().SequenceEqual(submitted))return Results.BadRequest(new{success=false,message="Course list does not match order"});
            await using var tx=(SqlTransaction)await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            foreach(var id in ids){await using var c=new SqlCommand("SELECT TOP 1 duration_days FROM dbo.courses WHERE id=@c AND status=N'active'",db,tx);Db.Add(c,"@c",id);var dur=await c.ExecuteScalarAsync();if(dur is null)throw new InvalidOperationException($"Course {id} no longer available");await using var ins=new SqlCommand(@"IF EXISTS(SELECT 1 FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c) UPDATE dbo.course_enrollments SET purchase_status=N'paid',purchased_at=SYSUTCDATETIME(),start_at=SYSUTCDATETIME(),expires_at=DATEADD(day,@d,SYSUTCDATETIME()),updated_at=SYSUTCDATETIME() WHERE id=(SELECT MAX(id) FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c) ELSE INSERT dbo.course_enrollments(user_id,course_id,purchase_status,purchased_at,start_at,expires_at,created_at,updated_at) VALUES(@u,@c,N'paid',SYSUTCDATETIME(),SYSUTCDATETIME(),DATEADD(day,@d,SYSUTCDATETIME()),SYSUTCDATETIME(),SYSUTCDATETIME())",db,tx);Db.Add(ins,"@u",uid);Db.Add(ins,"@c",id);Db.Add(ins,"@d",Convert.ToInt32(dur));await ins.ExecuteNonQueryAsync();}
            await using(var up=new SqlCommand("UPDATE dbo.bulk_orders SET payment_id=@p,payment_status=N'paid',updated_at=SYSUTCDATETIME() WHERE id=@id",db,tx)){Db.Add(up,"@p",payment);Db.Add(up,"@id",row["id"]);await up.ExecuteNonQueryAsync();}
            await tx.CommitAsync();return Results.Ok(new{success=true,verified=true,message="Payment verified and all courses enrolled"});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Verify bulk payment failed");}
    }

    private static async Task<JsonElement> RazorpayOrder(IHttpClientFactory f,string key,string secret,long amount,string receipt)
    {
        var client=f.CreateClient();client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Basic",Basic(key,secret));
        var response=await client.PostAsJsonAsync("https://api.razorpay.com/v1/orders",new{amount,currency="INR",receipt});var body=await response.Content.ReadAsStringAsync();
        if(!response.IsSuccessStatusCode)throw new InvalidOperationException("Razorpay order API rejected the request: "+body);
        using var doc=JsonDocument.Parse(body);return doc.RootElement.Clone();
    }
    private static async Task<JsonElement> RazorpayPayment(IHttpClientFactory f,string key,string secret,string id)
    {
        var client=f.CreateClient();client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Basic",Basic(key,secret));
        var response=await client.GetAsync("https://api.razorpay.com/v1/payments/"+Uri.EscapeDataString(id));var body=await response.Content.ReadAsStringAsync();
        if(!response.IsSuccessStatusCode)throw new InvalidOperationException("Unable to verify Razorpay payment: "+body);
        using var doc=JsonDocument.Parse(body);return doc.RootElement.Clone();
    }
    private static bool ValidSignature(string order,string payment,string signature,string secret)
    {
        using var hmac=new HMACSHA256(Encoding.UTF8.GetBytes(secret));var expected=Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(order+"|"+payment))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected),Encoding.UTF8.GetBytes(signature.ToLowerInvariant()));
    }

    private static string LiveKitJwt(string apiKey,string apiSecret,string subject,string name,object videoGrant,int seconds)
    {
        static string B64(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
        var head=B64(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\",\"typ\":\"JWT\"}"));var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload=B64(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string,object?>{{"iss",apiKey},{"sub",subject},{"name",name},{"iat",now},{"exp",now+seconds},{"video",videoGrant}}));
        var unsigned=head+"."+payload;using var hmac=new HMACSHA256(Encoding.UTF8.GetBytes(apiSecret));return unsigned+"."+B64(hmac.ComputeHash(Encoding.UTF8.GetBytes(unsigned)));
    }
    private static async Task<IResult> LiveKitToken(HttpContext ctx,IConfiguration cfg)
    {
        using var j=await Body(ctx.Request);var uid=Db.I(j.RootElement,"user_id");var room=Db.S(j.RootElement,"room_name");
        if(uid<=0||room.Length==0)return Results.BadRequest(new{success=false,message="user_id and room_name are required"});
        try{var key=Required(cfg,"LiveKit:ApiKey","LIVEKIT_API_KEY");var secret=Required(cfg,"LiveKit:ApiSecret","LIVEKIT_API_SECRET");var url=Required(cfg,"LiveKit:Url","LIVEKIT_URL");
            await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("SELECT TOP 1 id,name,email,status,user_type FROM dbo.userregister WHERE id=@id",db);Db.Add(cmd,"@id",uid);var user=await Db.Row(cmd);
            if(user is null)return Results.NotFound(new{success=false,message="User not found"});if(Convert.ToInt32(user["status"])!=1)return Results.Json(new{success=false,message="Your account is inactive"},statusCode:403);
            var token=LiveKitJwt(key,secret,"user_"+uid,Convert.ToString(user["name"])??"Student",new{roomJoin=true,room,canPublish=string.Equals(Convert.ToString(user["user_type"]),"teacher",StringComparison.OrdinalIgnoreCase),canSubscribe=true,canPublishData=true},7200);
            return Results.Ok(new{success=true,message="LiveKit token generated",token,livekit_url=url,room_name=room,user=new{id=uid,name=user["name"],email=user["email"]},expires_at=DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeSeconds()});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"LiveKit token failed");}
    }
    private static IResult EgressToken(HttpContext ctx,IConfiguration cfg)
    {
        try{var key=Required(cfg,"LiveKit:ApiKey","LIVEKIT_API_KEY");var secret=Required(cfg,"LiveKit:ApiSecret","LIVEKIT_API_SECRET");var token=LiveKitJwt(key,secret,"mehnatse-server","MehnatSe Egress",new{roomRecord=true},3600);return Results.Text(token,"text/plain");}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Egress token failed");}
    }
    private static async Task<IResult> StartEgress(HttpContext ctx,IConfiguration cfg,IHttpClientFactory factory)
    {
        using var j=await Body(ctx.Request);var uid=Db.I(j.RootElement,"user_id");var course=Db.I(j.RootElement,"course_id");var section=Db.I(j.RootElement,"section_id");var lecture=Db.I(j.RootElement,"lecture_id");var room=Db.S(j.RootElement,"room_name");var title=Db.S(j.RootElement,"title");
        if(uid<=0||course<=0||section<=0||lecture<=0||room.Length==0||title.Length==0||room.Length>150||!System.Text.RegularExpressions.Regex.IsMatch(room,"^[A-Za-z0-9_-]+$"))return Results.BadRequest(new{success=false,message="Required fields are missing or room_name is invalid"});
        try{var auth=await AuthEndpoints.RequireUser(ctx,cfg);if(auth is null||auth.Value.Id!=uid||auth.Value.Role!="teacher")return Results.Json(new{success=false,message="Active teacher authentication required"},statusCode:403);
            var lkKey=Required(cfg,"LiveKit:ApiKey","LIVEKIT_API_KEY");var lkSecret=Required(cfg,"LiveKit:ApiSecret","LIVEKIT_API_SECRET");var lkUrl=Required(cfg,"LiveKit:Url","LIVEKIT_URL").TrimEnd('/');
            var r2Key=Required(cfg,"R2:AccessKey","R2_ACCESS_KEY");var r2Secret=Required(cfg,"R2:SecretKey","R2_SECRET_KEY");var bucket=Required(cfg,"R2:Bucket","R2_BUCKET");var endpoint=Required(cfg,"R2:Endpoint","R2_ENDPOINT");var publicBase=Required(cfg,"R2:PublicBaseUrl","R2_PUBLIC_BASE_URL");
            await using var db=await Db.OpenAsync();await using var active=new SqlCommand("SELECT TOP 1 id FROM dbo.live_recordings WHERE room_name=@r AND status IN(N'recording',N'processing')",db);Db.Add(active,"@r",room);var activeId=await active.ExecuteScalarAsync();if(activeId is not null)return Results.Conflict(new{success=false,message="A recording is already active for this room",recording_id=activeId});
            var file=$"recordings/{room}/{room}-{{time}}.mp4";var hlsFolder=$"recordings/{room}/hls/";var playlist=hlsFolder+room+".m3u8";var live=hlsFolder+room+"-live.m3u8";var baseUrl=publicBase.TrimEnd('/');
            var token=LiveKitJwt(lkKey,lkSecret,"mehnatse-egress-"+uid,"MehnatSe Egress",new{roomRecord=true},3600);
            var payload=new{room_name=room,template=new{layout="speaker"},preset="H264_720P_30",outputs=new object[]{new{file=new{file_type="MP4",filepath=file,disable_manifest=false}},new{segments=new{filename_prefix=hlsFolder+room,playlist_name=playlist,live_playlist_name=live,segment_duration=2}}},storage=new{s3=new{access_key=r2Key,secret=r2Secret,region="auto",bucket,endpoint,force_path_style=true}}};
            var client=factory.CreateClient();client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);
            var response=await client.PostAsJsonAsync(lkUrl+"/twirp/livekit.Egress/StartEgress",payload);var body=await response.Content.ReadAsStringAsync();if(!response.IsSuccessStatusCode)return Results.Json(new{success=false,message="LiveKit Egress start failed",http_code=(int)response.StatusCode,livekit_response=body},statusCode:502);
            using var result=JsonDocument.Parse(body);var egress=result.RootElement.GetProperty("egress_id").GetString()??throw new InvalidOperationException("LiveKit did not return egress_id");
            await using var save=new SqlCommand(@"INSERT dbo.live_recordings(course_id,section_id,lecture_id,egress_id,room_name,title,video_url,object_key,duration_seconds,file_size_bytes,status,hls_live_url,hls_archive_url,started_at,created_at,updated_at)
                OUTPUT INSERTED.id VALUES(@c,@s,@l,@e,@r,@t,NULL,@key,0,0,N'recording',@live,@archive,SYSUTCDATETIME(),SYSUTCDATETIME(),SYSUTCDATETIME())",db);
            Db.Add(save,"@c",course);Db.Add(save,"@s",section);Db.Add(save,"@l",lecture);Db.Add(save,"@e",egress);Db.Add(save,"@r",room);Db.Add(save,"@t",title);Db.Add(save,"@key",file);Db.Add(save,"@live",baseUrl+"/"+live);Db.Add(save,"@archive",baseUrl+"/"+playlist);
            var id=Convert.ToInt64(await save.ExecuteScalarAsync());return Results.Ok(new{success=true,message="Live recording started successfully",recording_id=id,egress_id=egress,room_name=room,recording_status="recording",hls_live_url=baseUrl+"/"+live,hls_archive_url=baseUrl+"/"+playlist,mp4_url=(string?)null,recording_path=file,livekit_status=result.RootElement.TryGetProperty("status",out var st)?st.ToString():null});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Start egress failed");}
    }
    private static async Task<IResult> StopEgress(HttpContext ctx,IConfiguration cfg,IHttpClientFactory factory)
    {
        using var j=await Body(ctx.Request);var id=Db.S(j.RootElement,"egress_id");if(id.Length==0)return Results.BadRequest(new{success=false,message="egress_id is required"});
        try{var auth=await AuthEndpoints.RequireUser(ctx,cfg);if(auth is null||auth.Value.Role!="teacher")return Results.Json(new{success=false,message="Teacher authentication required"},statusCode:403);
            var key=Required(cfg,"LiveKit:ApiKey","LIVEKIT_API_KEY");var secret=Required(cfg,"LiveKit:ApiSecret","LIVEKIT_API_SECRET");var url=Required(cfg,"LiveKit:Url","LIVEKIT_URL").TrimEnd('/');var token=LiveKitJwt(key,secret,"mehnatse-egress-stop","MehnatSe Egress",new{roomRecord=true},3600);
            var client=factory.CreateClient();client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);var response=await client.PostAsJsonAsync(url+"/twirp/livekit.Egress/StopEgress",new{egress_id=id});var body=await response.Content.ReadAsStringAsync();if(!response.IsSuccessStatusCode)return Results.Json(new{success=false,message="LiveKit Egress stop failed",http_code=(int)response.StatusCode,livekit_response=body}, new JsonSerializerOptions(), "application/json", 502);
            await using var db=await Db.OpenAsync();await using var update=new SqlCommand("UPDATE dbo.live_recordings SET status=N'processing',ended_at=SYSUTCDATETIME(),updated_at=SYSUTCDATETIME() WHERE egress_id=@e",db);Db.Add(update,"@e",id);await update.ExecuteNonQueryAsync();
            return Results.Ok(new{success=true,message="Egress stop request successful",egress_id=id,livekit_response=body});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Stop egress failed");}
    }
}
