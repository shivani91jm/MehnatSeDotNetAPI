using Microsoft.Data.SqlClient;
using System.Text.Json;

static class ContentEndpoints
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/add_contact.php", AddContact).Accepts<ContactBody>("application/json").Accepts<ContactBody>("application/x-www-form-urlencoded");
        app.MapGet("/api/contact_msg.php", ContactList);
        app.MapPost("/api/add_services.php", AddService).Accepts<ServiceForm>("multipart/form-data");
        app.MapMethods("/api/get_services.php", new[]{"GET","POST"}, (HttpRequest request, int? id) => GetServices(request)).Accepts<IdForm>("application/x-www-form-urlencoded");
        app.MapPost("/api/edit_service.php", EditService).Accepts<ServiceUpdateForm>("multipart/form-data");
        app.MapPost("/api/delete_service.php", DeleteService).Accepts<IdForm>("application/x-www-form-urlencoded");
        app.MapGet("/api/blogs_list.php", Blogs);
        app.MapGet("/api/blog_single.php", (HttpRequest request, int? id) => Blog(request));
        app.MapPost("/api/blog_create.php", CreateBlog);
        app.MapPost("/api/blog_update.php", UpdateBlog).Accepts<BlogUpdateForm>("multipart/form-data");
        app.MapGet("/api/blog_delete.php", (HttpRequest request, int? id) => DeleteBlog(request));
    }

    private static async Task<IResult> AddContact(HttpRequest request)
    {
        using var j=await Db.Json(request);var name=Db.S(j.RootElement,"name");var email=Db.S(j.RootElement,"email");var message=Db.S(j.RootElement,"message");var phone=Db.S(j.RootElement,"phone");
        if(name.Length==0||email.Length==0||message.Length==0)return Results.BadRequest(new{status="error",message="Required fields missing"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("INSERT dbo.contact_messages(name,email,phone,message) VALUES(@n,@e,@p,@m)",db);Db.Add(cmd,"@n",name);Db.Add(cmd,"@e",email);Db.Add(cmd,"@p",phone);Db.Add(cmd,"@m",message);await cmd.ExecuteNonQueryAsync();return Results.Ok(new{status="success",message="Contact saved successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Save contact failed");}
    }
    private static async Task<IResult> ContactList()
    {
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("SELECT * FROM dbo.contact_messages ORDER BY id DESC",db);return Results.Json(await Db.Rows(cmd));}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Load contacts failed");}
    }
    private static async Task<IResult> AddService(HttpRequest request)
    {
        var f=await request.ReadFormAsync();var title=f["title"].ToString();var category=f["category"].ToString();if(title.Length==0||category.Length==0)return Results.BadRequest(new{status=false,message="Title and Category are required"});
        try{var image=await Db.SaveUpload(f.Files.GetFile("image"),"uploads",new[]{".jpg",".jpeg",".png",".webp",".gif"});
            await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("INSERT dbo.services(category,title,short_description,full_description,image) VALUES(@c,@t,@s,@f,@i)",db);
            Db.Add(cmd,"@c",category);Db.Add(cmd,"@t",title);Db.Add(cmd,"@s",f["short_description"].ToString());Db.Add(cmd,"@f",f["full_description"].ToString());Db.Add(cmd,"@i",image);await cmd.ExecuteNonQueryAsync();return Results.Ok(new{status=true,message="Service added successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Add service failed");}
    }
    private static async Task<IResult> GetServices(HttpRequest request)
    {
        try{await using var db=await Db.OpenAsync();var id=request.Query["id"].ToString();await using var cmd=new SqlCommand(string.IsNullOrWhiteSpace(id)?"SELECT * FROM dbo.services ORDER BY id DESC":"SELECT * FROM dbo.services WHERE id=@id",db);if(!string.IsNullOrWhiteSpace(id))Db.Add(cmd,"@id",int.TryParse(id,out var n)?n:0);return Results.Ok(new{status=true,data=await Db.Rows(cmd)});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Get services failed");}
    }
    private static async Task<IResult> EditService(HttpRequest request)
    {
        var f=await request.ReadFormAsync();if(!int.TryParse(f["id"],out var id)||id<=0)return Results.BadRequest(new{status=false,message="Service ID required"});
        try{await using var db=await Db.OpenAsync();var image=await Db.SaveUpload(f.Files.GetFile("image"),"uploads",new[]{".jpg",".jpeg",".png",".webp",".gif"});
            var sql=image is null?"UPDATE dbo.services SET category=@c,title=@t,short_description=@s,full_description=@f WHERE id=@id":"UPDATE dbo.services SET category=@c,title=@t,short_description=@s,full_description=@f,image=@i WHERE id=@id";
            await using var cmd=new SqlCommand(sql,db);Db.Add(cmd,"@c",f["category"].ToString());Db.Add(cmd,"@t",f["title"].ToString());Db.Add(cmd,"@s",f["short_description"].ToString());Db.Add(cmd,"@f",f["full_description"].ToString());Db.Add(cmd,"@id",id);if(image is not null)Db.Add(cmd,"@i",image);
            var n=await cmd.ExecuteNonQueryAsync();return n==0?Results.NotFound(new{status=false,message="Service not found"}):Results.Ok(new{status=true,message="Service updated successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Edit service failed");}
    }
    private static async Task<IResult> DeleteService(HttpRequest request)
    {
        var f=await request.ReadFormAsync();if(!int.TryParse(f["id"],out var id)||id<=0)return Results.BadRequest(new{status=false,message="Service ID required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("DELETE dbo.services WHERE id=@id",db);Db.Add(cmd,"@id",id);var n=await cmd.ExecuteNonQueryAsync();return n==0?Results.NotFound(new{status=false,message="Service not found"}):Results.Ok(new{status=true,message="Service deleted successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Delete service failed");}
    }
    private static async Task<IResult> Blogs()
    {
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("SELECT * FROM dbo.blogs ORDER BY id DESC",db);return Results.Json(await Db.Rows(cmd));}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Get blogs failed");}
    }
    private static async Task<IResult> Blog(int? id)
    {
        if(id is null or <=0)return Results.BadRequest(new{status=false,message="ID required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("SELECT * FROM dbo.blogs WHERE id=@id",db);Db.Add(cmd,"@id",id);var row=await Db.Row(cmd);return row is null?Results.NotFound(new{status=false,message="Blog not found"}):Results.Json(row);}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Get blog failed");}
    }
    private static async Task<IResult> CreateBlog(HttpRequest request)
    {
        var f=await request.ReadFormAsync();var title=f["title"].ToString();var author=f["author"].ToString();if(title.Length==0||author.Length==0)return Results.BadRequest(new{success=false,message="Title and author are required"});
        try{var image=await Db.SaveUpload(f.Files.GetFile("image"),"uploads",new[]{".jpg",".jpeg",".png",".webp"});var banner=await Db.SaveUpload(f.Files.GetFile("banner_image"),"uploads",new[]{".jpg",".jpeg",".png",".webp"});
            await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand(@"INSERT dbo.blogs(title,author,image,banner_image,badge,short_description,full_description,published_date,meta_title,meta_keywords,meta_description,canonical_url,meta_robots)
                VALUES(@t,@a,@i,@b,@badge,@short,@full,@date,@mt,@mk,@md,@url,@robots)",db);
            AddBlogParams(cmd,f,title,author,image,banner);await cmd.ExecuteNonQueryAsync();return Results.Ok(new{success=true,message="Blog created successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Create blog failed");}
    }
    private static async Task<IResult> UpdateBlog(HttpRequest request)
    {
        var f=await request.ReadFormAsync();if(!int.TryParse(f["id"],out var id)||id<=0)return Results.BadRequest(new{success=false,message="ID required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand(@"UPDATE dbo.blogs SET title=@t,author=@a,badge=@badge,short_description=@short,full_description=@full,published_date=@date,
                image=COALESCE(@i,image),banner_image=COALESCE(@b,banner_image),meta_title=@mt,meta_keywords=@mk,meta_description=@md,canonical_url=@url,meta_robots=@robots WHERE id=@id",db);
            var image=await Db.SaveUpload(f.Files.GetFile("image"),"uploads",new[]{".jpg",".jpeg",".png",".webp"});var banner=await Db.SaveUpload(f.Files.GetFile("banner_image"),"uploads",new[]{".jpg",".jpeg",".png",".webp"});
            AddBlogParams(cmd,f,f["title"].ToString(),f["author"].ToString(),image,banner);Db.Add(cmd,"@id",id);var n=await cmd.ExecuteNonQueryAsync();return n==0?Results.NotFound(new{success=false,message="Blog not found"}):Results.Ok(new{success=true,message="Blog updated successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Update blog failed");}
    }
    private static void AddBlogParams(SqlCommand cmd,IFormCollection f,string title,string author,string? image,string? banner)
    {
        Db.Add(cmd,"@t",title);Db.Add(cmd,"@a",author);Db.Add(cmd,"@i",image);Db.Add(cmd,"@b",banner);Db.Add(cmd,"@badge",f["badge"].ToString());Db.Add(cmd,"@short",f["short_description"].ToString());Db.Add(cmd,"@full",f["full_description"].ToString());
        Db.Add(cmd,"@date",DateTime.TryParse(f["published_date"].ToString(),out var date)?date.Date:DateTime.UtcNow.Date);Db.Add(cmd,"@mt",f["meta_title"].ToString());Db.Add(cmd,"@mk",f["meta_keywords"].ToString());Db.Add(cmd,"@md",f["meta_description"].ToString());Db.Add(cmd,"@url",f["canonical_url"].ToString());Db.Add(cmd,"@robots",string.IsNullOrWhiteSpace(f["meta_robots"])? "index, follow":f["meta_robots"].ToString());
    }
    private static async Task<IResult> DeleteBlog(HttpRequest request)
    {
        var idText=request.Query["id"].ToString();if(string.IsNullOrEmpty(idText)){var f=await request.ReadFormAsync();idText=f["id"].ToString();}
        if(!int.TryParse(idText,out var id)||id<=0)return Results.BadRequest(new{success=false,message="ID required"});
        try{await using var db=await Db.OpenAsync();await using var cmd=new SqlCommand("DELETE dbo.blogs WHERE id=@id",db);Db.Add(cmd,"@id",id);var n=await cmd.ExecuteNonQueryAsync();return n==0?Results.NotFound(new{success=false,message="Blog not found"}):Results.Ok(new{success=true,message="Deleted successfully"});}
        catch(Exception ex){return Db.Error(Db.Logger!,ex,"Delete blog failed");}
    }
}
