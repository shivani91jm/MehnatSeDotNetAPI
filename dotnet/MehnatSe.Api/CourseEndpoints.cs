using Microsoft.Data.SqlClient;
using System.Globalization;
using System.Text.Json;

static class CourseEndpoints
{
    public static void Map(WebApplication app, IConfiguration config)
    {
        app.MapGet("/api/getlistcourse.php", ListCourses);
        app.MapGet("/api/get_single_course.php", SingleCourse);
        app.MapPost("/api/course.php", CreateCourse).Accepts<CourseForm>("multipart/form-data");
        app.MapPost("/api/update_course.php", UpdateCourse).Accepts<CourseUpdateForm>("multipart/form-data");
        app.MapPost("/api/delete_course.php", DeleteCourse).Accepts<IdForm>("application/x-www-form-urlencoded");
        app.MapPost("/api/course/get_sections.php", GetSections).Accepts<UserCourseBody>("application/json").Accepts<UserCourseBody>("application/x-www-form-urlencoded");
        app.MapPost("/api/course/create_lecture.php", CreateLecture).Accepts<LectureForm>("multipart/form-data");
        app.MapPost("/api/check_enrollment.php", CheckEnrollment).Accepts<UserCourseBody>("application/json");
        app.MapGet("/api/course/course_details.php", (HttpRequest request, int? user_id, int? course_id) => CourseDetails(request));
        app.MapPost("/api/course/course_details.php", CourseDetails).Accepts<UserCourseBody>("application/json").Accepts<UserCourseBody>("application/x-www-form-urlencoded");
        app.MapGet("/api/course/my_courselist.php", (HttpRequest request, int? user_id) => MyCourses(request));
        app.MapPost("/api/course/my_courselist.php", MyCourses).Accepts<UserIdBody>("application/json").Accepts<UserIdBody>("application/x-www-form-urlencoded");
    }

    private static async Task<IResult> ListCourses()
    {
        try { await using var db=await Db.OpenAsync(); await using var cmd=new SqlCommand("SELECT * FROM dbo.courses ORDER BY category,title",db); return Results.Json(await Db.Rows(cmd)); }
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Course list failed");}
    }
    private static async Task<IResult> SingleCourse(int? id)
    {
        if(id is null or <=0)return Results.BadRequest(new{error="ID required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("SELECT * FROM dbo.courses WHERE id=@id",db);Db.Add(cmd,"@id",id);var row=await Db.Row(cmd);return row is null?Results.NotFound(new{error="Course not found"}):Results.Json(row);}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Course detail failed");}
    }
    private static async Task<IResult> CreateCourse(HttpRequest request)
    {
        var f=await request.ReadFormAsync();var category=f["category"].ToString().Trim();var title=f["title"].ToString().Trim();
        if(category.Length==0||title.Length==0)return Results.BadRequest(new{message="Category and title are required"});
        try{
            var image=await Db.SaveUpload(f.Files.GetFile("image"),"uploads",new[]{".jpg",".jpeg",".png",".gif",".webp"});
            await using var db=await Db.OpenAsync();
            await using var cmd=new SqlCommand(@"INSERT dbo.courses(category,title,short_description,full_description,teacher_name,last_updated,review_start,price,image,status)
                OUTPUT INSERTED.id VALUES(@category,@title,@short,@full,@teacher,@updated,@review,@price,@image,N'active')",db);
            Db.Add(cmd,"@category",category);Db.Add(cmd,"@title",title);Db.Add(cmd,"@short",f["short_description"].ToString());Db.Add(cmd,"@full",f["full_description"].ToString());
            Db.Add(cmd,"@teacher",f["teacher_name"].ToString());Db.Add(cmd,"@updated",f["last_updated"].ToString());Db.Add(cmd,"@review",f["review_start"].ToString());Db.Add(cmd,"@price",f["price"].ToString());Db.Add(cmd,"@image",image);
            var id=Convert.ToInt32(await cmd.ExecuteScalarAsync());return Results.Ok(new{message="Course added successfully",courseId=id,image});
        }catch(InvalidOperationException ex){return Results.BadRequest(new{error=ex.Message});}catch(Exception ex){return Db.Error(Db.Logger!,ex,"Create course failed");}
    }
    private static async Task<IResult> UpdateCourse(HttpRequest request)
    {
        var f=await request.ReadFormAsync();if(!int.TryParse(f["id"],out var id)||id<=0)return Results.BadRequest(new{error="ID required"});
        try{
            await using var db=await Db.OpenAsync();
            await using var get=new SqlCommand("SELECT * FROM dbo.courses WHERE id=@id",db);Db.Add(get,"@id",id);var old=await Db.Row(get);
            if(old is null)return Results.NotFound(new{error="Course not found"});
            var image=Convert.ToString(old["image"]);
            var uploaded=await Db.SaveUpload(f.Files.GetFile("image"),"uploads",new[]{".jpg",".jpeg",".png",".gif",".webp"});if(uploaded is not null)image=uploaded;
            await using var cmd=new SqlCommand(@"UPDATE dbo.courses SET category=@category,title=@title,short_description=@short,full_description=@full,
                teacher_name=@teacher,last_updated=@updated,review_start=@review,price=@price,image=@image WHERE id=@id",db);
            Db.Add(cmd,"@category",Val(f,"category",old));Db.Add(cmd,"@title",Val(f,"title",old));Db.Add(cmd,"@short",Val(f,"short_description",old));Db.Add(cmd,"@full",Val(f,"full_description",old));
            Db.Add(cmd,"@teacher",Val(f,"teacher_name",old));Db.Add(cmd,"@updated",Val(f,"last_updated",old));Db.Add(cmd,"@review",Val(f,"review_start",old));Db.Add(cmd,"@price",Val(f,"price",old));Db.Add(cmd,"@image",image);Db.Add(cmd,"@id",id);
            await cmd.ExecuteNonQueryAsync();return Results.Ok(new{success=true,message="Course updated successfully",image});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Update course failed");}
    }
    private static object? Val(IFormCollection f,string key,Dictionary<string,object?> old)=>f.ContainsKey(key)?f[key].ToString():old.GetValueOrDefault(key);
    private static async Task<IResult> DeleteCourse(HttpRequest request)
    {
        var f=await request.ReadFormAsync();if(!int.TryParse(f["id"],out var id)||id<=0)return Results.BadRequest(new{error="ID required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("DELETE dbo.courses WHERE id=@id",db);Db.Add(cmd,"@id",id);var n=await cmd.ExecuteNonQueryAsync();return n==0?Results.NotFound(new{error="Course not found"}):Results.Ok(new{message="Course deleted"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Delete course failed");}
    }
    private static async Task<IResult> GetSections(HttpRequest request)
    {
        using var j=await Db.RequestJson(request);var user=Db.I(j.RootElement,"user_id");var course=Db.I(j.RootElement,"course_id");
        if(user<=0||course<=0)return Results.BadRequest(new{success=false,message="user_id and course_id required"});
        try{await using var db=await Db.OpenAsync();await using var teacher=new SqlCommand("SELECT TOP 1 id FROM dbo.userregister WHERE id=@u AND user_type=N'teacher' AND status=1",db);Db.Add(teacher,"@u",user);
            if(await teacher.ExecuteScalarAsync() is null)return Results.Json(new{success=false,message="Active teacher account required"},statusCode:403);
            await using var exists=new SqlCommand("SELECT TOP 1 id FROM dbo.courses WHERE id=@c",db);Db.Add(exists,"@c",course);if(await exists.ExecuteScalarAsync() is null)return Results.NotFound(new{success=false,message="Course not found"});
            await using var cmd=new SqlCommand("SELECT id,title FROM dbo.course_sections WHERE course_id=@c ORDER BY sort_order,id",db);Db.Add(cmd,"@c",course);
            return Results.Ok(new{success=true,sections=await Db.Rows(cmd)});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Get sections failed");}
    }
    private static async Task<IResult> CreateLecture(HttpRequest request)
    {
        var f=await request.ReadFormAsync();int.TryParse(f["user_id"],out var user);int.TryParse(f["course_id"],out var course);int.TryParse(f["section_id"],out var section);
        var title=f["title"].ToString().Trim();var type=f["lecture_type"].ToString();
        if(user<=0||course<=0||section<=0||title.Length==0||type is not ("recorded" or "live"))return Results.BadRequest(new{success=false,message="Required fields missing"});
        try{
            await using var db=await Db.OpenAsync();
            await using var t=new SqlCommand("SELECT TOP 1 id FROM dbo.userregister WHERE id=@u AND user_type=N'teacher' AND status=1",db);Db.Add(t,"@u",user);if(await t.ExecuteScalarAsync() is null)return Results.Json(new{success=false,message="Teacher account required"},statusCode:403);
            await using var s=new SqlCommand("SELECT TOP 1 id FROM dbo.course_sections WHERE id=@s AND course_id=@c",db);Db.Add(s,"@s",section);Db.Add(s,"@c",course);if(await s.ExecuteScalarAsync() is null)return Results.BadRequest(new{success=false,message="Section does not belong to this course"});
            var file=f.Files.GetFile("thumbnail");if(file is null||file.Length==0)return Results.BadRequest(new{success=false,message="Please upload a thumbnail"});
            var thumbnail=await Db.SaveUpload(file,"uploads/lectures",new[]{".jpg",".jpeg",".png",".webp"},5*1024*1024);
            await using var cmd=new SqlCommand(@"INSERT dbo.course_lectures(section_id,title,description,lecture_type,video_url,thumbnail_url,duration,sort_order,status)
                OUTPUT INSERTED.id VALUES(@s,@title,@desc,@type,N'pending',@thumb,0,0,N'active')",db);
            Db.Add(cmd,"@s",section);Db.Add(cmd,"@title",title);Db.Add(cmd,"@desc",f["description"].ToString());Db.Add(cmd,"@type",type=="recorded"?"video":"live");Db.Add(cmd,"@thumb",thumbnail);
            var id=Convert.ToInt64(await cmd.ExecuteScalarAsync());return Results.Ok(new{success=true,message="Lecture created successfully",lecture_id=id,section_id=section,course_id=course,title,lecture_type=type,thumbnail_url=thumbnail});
        }catch(InvalidOperationException ex){return Results.BadRequest(new{success=false,message=ex.Message});}catch(Exception ex){return Db.Error(Db.Logger!,ex,"Create lecture failed");}
    }
    private static async Task<IResult> CheckEnrollment(HttpRequest request)
    {
        using var j=await Db.Json(request);var uid=Db.I(j.RootElement,"user_id");var cid=Db.I(j.RootElement,"course_id");
        if(uid<=0||cid<=0)return Results.BadRequest(new{success=false,message="user_id and course_id are required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand(@"SELECT TOP 1 id,user_id,course_id,purchase_status,purchased_at,start_at,expires_at FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c ORDER BY id DESC",db);
            Db.Add(cmd,"@u",uid);Db.Add(cmd,"@c",cid);var row=await Db.Row(cmd);
            if(row is null)return Results.Ok(new{success=true,enrolled=false,expired=false,message="Course not purchased"});
            var status=Convert.ToString(row["purchase_status"]);var expiry=row["expires_at"] is DateTime dt?dt:(DateTime?)null;
            if(status=="paid"&&expiry.HasValue&&expiry.Value<=DateTime.UtcNow){await using var up=new SqlCommand("UPDATE dbo.course_enrollments SET purchase_status=N'expired',updated_at=SYSUTCDATETIME() WHERE id=@id",db);Db.Add(up,"@id",row["id"]);await up.ExecuteNonQueryAsync();return Results.Ok(new{success=true,enrolled=false,expired=true,status="expired",message="Course has expired"});}
            return status=="paid"?Results.Ok(new{success=true,enrolled=true,expired=false,status="paid",message="Course is active",data=row}):Results.Ok(new{success=true,enrolled=false,expired=false,status,message="Course is not active"});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Check enrollment failed");}
    }
    private static async Task<IResult> CourseDetails(HttpRequest request)
    {
        using var j=await Db.RequestJson(request);var uid=Db.I(j.RootElement,"user_id",int.TryParse(request.Query["user_id"],out var u)?u:0);var cid=Db.I(j.RootElement,"course_id",int.TryParse(request.Query["course_id"],out var c)?c:0);
        if(uid<=0||cid<=0)return Results.BadRequest(new{success=false,message="user_id and course_id are required"});
        try{await using var db=await Db.OpenAsync();await using var ccmd=new SqlCommand("SELECT id,title,full_description,image,price,status FROM dbo.courses WHERE id=@id",db);Db.Add(ccmd,"@id",cid);var course=await Db.Row(ccmd);if(course is null)return Results.NotFound(new{success=false,message="Course not found"});
            await using var ecmd=new SqlCommand("SELECT TOP 1 id,purchase_status,purchased_at,start_at,expires_at FROM dbo.course_enrollments WHERE user_id=@u AND course_id=@c ORDER BY id DESC",db);Db.Add(ecmd,"@u",uid);Db.Add(ecmd,"@c",cid);var enr=await Db.Row(ecmd);
            var start=enr?.GetValueOrDefault("start_at");var expires=enr?.GetValueOrDefault("expires_at");var enrolled=enr is not null&&Convert.ToString(enr["purchase_status"])=="paid";var expDate=expires as DateTime?;var expired=enrolled&&expDate.HasValue&&expDate.Value<=DateTime.UtcNow;
            var remaining=(!expired&&expDate.HasValue)?Math.Max(0,(long)(expDate.Value-DateTime.UtcNow).TotalSeconds):0L;var days=(int)Math.Ceiling(remaining/86400d);
            var data=new Dictionary<string,object?>{{"id",course["id"]},{"title",course["title"]},{"description",course["full_description"]},{"thumbnail",course["image"]},{"price",decimal.TryParse(Convert.ToString(course["price"]),NumberStyles.Any,CultureInfo.InvariantCulture,out var p)?p:0m},{"enrolled",enrolled},{"expired",expired},{"start_at",start},{"expires_at",expires},{"remaining_days",days},{"remaining_seconds",remaining},{"sections",new List<object>()}};
            if(enrolled&&!expired){
                var sections=(List<object>)data["sections"]!;
                await using var scmd=new SqlCommand("SELECT id,title,sort_order FROM dbo.course_sections WHERE course_id=@c ORDER BY sort_order,id",db);Db.Add(scmd,"@c",cid);var sectionRows=await Db.Rows(scmd);
                foreach(var sec in sectionRows){
                    await using var lcmd=new SqlCommand(@"SELECT l.id,l.title,l.video_url,l.duration,COALESCE(lp.completed,0) completed,COALESCE(lp.watched_seconds,0) watched_seconds,
                        lr.id recording_id,lr.egress_id,lr.room_name,lr.video_url recording_url,lr.hls_live_url,lr.hls_archive_url,lr.status recording_status
                        FROM dbo.course_lectures l LEFT JOIN dbo.lecture_progress lp ON lp.lecture_id=l.id AND lp.user_id=@u
                        OUTER APPLY(SELECT TOP 1 * FROM dbo.live_recordings x WHERE x.lecture_id=l.id ORDER BY x.id DESC) lr
                        WHERE l.section_id=@s AND l.status=N'active' ORDER BY l.sort_order,l.id",db);
                    Db.Add(lcmd,"@u",uid);Db.Add(lcmd,"@s",sec["id"]);var lectures=await Db.Rows(lcmd);
                    sections.Add(new{ id=sec["id"],title=sec["title"],lectures=lectures.Select(x=>new{ id=x["id"],title=x["title"],video_url=x["video_url"],recording_id=x["recording_id"],egress_id=x["egress_id"],room_name=x["room_name"],recording_url=x["recording_url"],hls_live_url=x["hls_live_url"],hls_archive_url=x["hls_archive_url"],recording_status=x["recording_status"],duration=x["duration"],completed=Convert.ToBoolean(x["completed"]),watched_seconds=x["watched_seconds"]})});
                }
            }
            return Results.Ok(new{success=true,course=data});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"Course details failed");}
    }
    private static async Task<IResult> MyCourses(HttpRequest request)
    {
        using var j=await Db.RequestJson(request);var uid=Db.I(j.RootElement,"user_id",int.TryParse(request.Query["user_id"],out var u)?u:0);if(uid<=0)return Results.BadRequest(new{success=false,message="user_id is required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand(@"SELECT ce.id enrollment_id,ce.user_id,ce.course_id,ce.purchase_status,ce.purchased_at,ce.start_at,ce.expires_at,c.title,c.full_description,c.image,c.price,c.status
            FROM dbo.course_enrollments ce INNER JOIN dbo.courses c ON c.id=ce.course_id WHERE ce.user_id=@u AND ce.purchase_status=N'paid' ORDER BY ce.id DESC",db);Db.Add(cmd,"@u",uid);var courses=new List<object>();
            foreach(var row in await Db.Rows(cmd)){
                var cid=Convert.ToInt32(row["course_id"]);var expiry=row["expires_at"] as DateTime?;var remaining=expiry.HasValue?Math.Max(0,(long)(expiry.Value-DateTime.UtcNow).TotalSeconds):0L;var expired=expiry.HasValue&&remaining==0;var sections=new List<object>();
                if(!expired){await using var scmd=new SqlCommand("SELECT id,title FROM dbo.course_sections WHERE course_id=@c ORDER BY sort_order,id",db);Db.Add(scmd,"@c",cid);
                    foreach(var sec in await Db.Rows(scmd)){await using var lcmd=new SqlCommand(@"SELECT l.id,l.title,l.video_url,l.duration,COALESCE(lp.completed,0) completed,COALESCE(lp.watched_seconds,0) watched_seconds FROM dbo.course_lectures l LEFT JOIN dbo.lecture_progress lp ON lp.lecture_id=l.id AND lp.user_id=@u WHERE l.section_id=@s AND l.status=N'active' ORDER BY l.sort_order,l.id",db);Db.Add(lcmd,"@u",uid);Db.Add(lcmd,"@s",sec["id"]);sections.Add(new{id=sec["id"],title=sec["title"],lectures=(await Db.Rows(lcmd)).Select(x=>new{id=x["id"],title=x["title"],video_url=x["video_url"],duration=x["duration"],completed=Convert.ToBoolean(x["completed"]),watched_seconds=x["watched_seconds"]})});}
                }
                courses.Add(new{id=cid,title=row["title"],description=row["full_description"],image=row["image"],price=decimal.TryParse(Convert.ToString(row["price"]),out var price)?price:0m,purchase_status=row["purchase_status"],purchased_at=row["purchased_at"],start_at=row["start_at"],expires_at=row["expires_at"],enrolled=true,expired,remaining_days=(int)Math.Ceiling(remaining/86400d),remaining_seconds=remaining,sections});
            }
            return Results.Ok(new{success=true,user_id=uid,total_courses=courses.Count,courses});
        }catch(Exception ex){return Db.Error(Db.Logger!,ex,"My courses failed");}
    }
}
