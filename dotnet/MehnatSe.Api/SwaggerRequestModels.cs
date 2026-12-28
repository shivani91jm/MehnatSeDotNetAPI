using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

public sealed class AdminLoginForm
{
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}
public sealed class UserLoginBody
{
    [JsonPropertyName("identifier")] public string Identifier { get; set; } = "";
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}
public sealed class RegisterBody
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("mobile")] public string Mobile { get; set; } = "";
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}
public sealed class UserCourseBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_id")] public int CourseId { get; set; }
}
public sealed class UserIdBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
}
public class CourseForm
{
    [JsonPropertyName("category")]
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("title")]
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("short_description")]
    [JsonPropertyName("short_description")] public string? Short_Description { get; set; }
    [JsonPropertyName("full_description")]
    [JsonPropertyName("full_description")] public string? Full_Description { get; set; }
    [JsonPropertyName("teacher_name")]
    public string? Teacher_Name { get; set; }
    [JsonPropertyName("last_updated")]
    public string? Last_Updated { get; set; }
    [JsonPropertyName("review_start")]
    public string? Review_Start { get; set; }
    [JsonPropertyName("price")]
    public string? Price { get; set; }
    [JsonPropertyName("image")]
    [JsonPropertyName("image")] public IFormFile? Image { get; set; }
}
public sealed class CourseUpdateForm : CourseForm { [JsonPropertyName("id")]
    public int Id { get; set; } }
public sealed class IdForm { [JsonPropertyName("id")] public int Id { get; set; } }
public sealed class LectureForm
{
    [JsonPropertyName("user_id")]
    [JsonPropertyName("user_id")] public int User_Id { get; set; }
    [JsonPropertyName("course_id")]
    [JsonPropertyName("course_id")] public int Course_Id { get; set; }
    [JsonPropertyName("section_id")]
    [JsonPropertyName("section_id")] public int Section_Id { get; set; }
    public string Title { get; set; } = "";
    [JsonPropertyName("description")]
    public string? Description { get; set; }
    [JsonPropertyName("lecture_type")]
    [JsonPropertyName("lecture_type")] public string Lecture_Type { get; set; } = "";
    [JsonPropertyName("thumbnail")]
    public IFormFile? Thumbnail { get; set; }
}
public sealed class ContactBody
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("phone")] public string? Phone { get; set; }
    [JsonPropertyName("message")] public string Message { get; set; } = "";
}
public class ServiceForm
{
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Short_Description { get; set; }
    public string? Full_Description { get; set; }
    public IFormFile? Image { get; set; }
}
public sealed class ServiceUpdateForm : ServiceForm { public int Id { get; set; } }
public class BlogForm
{
    public string Title { get; set; } = "";
    [JsonPropertyName("author")]
    public string Author { get; set; } = "";
    [JsonPropertyName("badge")]
    public string? Badge { get; set; }
    public string? Short_Description { get; set; }
    public string? Full_Description { get; set; }
    [JsonPropertyName("published_date")]
    [JsonPropertyName("published_date")] public string? Published_Date { get; set; }
    public IFormFile? Image { get; set; }
    [JsonPropertyName("banner_image")]
    [JsonPropertyName("banner_image")] public IFormFile? Banner_Image { get; set; }
}
public sealed class BlogUpdateForm : BlogForm { [JsonPropertyName("id")] public int Id { get; set; } }
public sealed class PaymentVerifyBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_id")] public int CourseId { get; set; }
    [JsonPropertyName("order_id")] public string OrderId { get; set; } = "";
    [JsonPropertyName("payment_id")] public string? PaymentId { get; set; }
    [JsonPropertyName("signature")] public string? Signature { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "";
}
public sealed class BulkOrderBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_ids")] public List<int> CourseIds { get; set; } = [];
    [JsonPropertyName("coupon_code")] public string? CouponCode { get; set; }
}
public sealed class BulkVerifyBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_ids")] public List<int>? CourseIds { get; set; }
    [JsonPropertyName("order_id")] public string OrderId { get; set; } = "";
    [JsonPropertyName("payment_id")] public string PaymentId { get; set; } = "";
    [JsonPropertyName("signature")] public string Signature { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "";
}
public sealed class CreateOrderBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_id")] public int CourseId { get; set; }
}
public sealed class LiveKitTokenBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("room_name")] public string RoomName { get; set; } = "";
}
public sealed class EgressStartBody
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_id")] public int CourseId { get; set; }
    [JsonPropertyName("section_id")] public int SectionId { get; set; }
    [JsonPropertyName("lecture_id")] public int LectureId { get; set; }
    [JsonPropertyName("room_name")] public string RoomName { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
}
public sealed class EgressStopBody
{
    [JsonPropertyName("egress_id")] public string EgressId { get; set; } = "";
}
