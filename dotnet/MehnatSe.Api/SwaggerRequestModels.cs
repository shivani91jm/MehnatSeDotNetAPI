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
public sealed class CourseForm
{
    public string Category { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Short_Description { get; set; }
    public string? Full_Description { get; set; }
    public string? Teacher_Name { get; set; }
    public string? Last_Updated { get; set; }
    public string? Review_Start { get; set; }
    public string? Price { get; set; }
    public IFormFile? Image { get; set; }
}
public sealed class CourseUpdateForm : CourseForm { public int Id { get; set; } }
public sealed class IdForm { public int Id { get; set; } }
public sealed class LectureForm
{
    public int User_Id { get; set; }
    public int Course_Id { get; set; }
    public int Section_Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Lecture_Type { get; set; } = "";
    public IFormFile? Thumbnail { get; set; }
}
public sealed class ContactBody
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("phone")] public string? Phone { get; set; }
    [JsonPropertyName("message")] public string Message { get; set; } = "";
}
public sealed class ServiceForm
{
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Short_Description { get; set; }
    public string? Full_Description { get; set; }
    public IFormFile? Image { get; set; }
}
public sealed class ServiceUpdateForm : ServiceForm { public int Id { get; set; } }
public sealed class BlogForm
{
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public string? Badge { get; set; }
    public string? Short_Description { get; set; }
    public string? Full_Description { get; set; }
    public string? Published_Date { get; set; }
    public IFormFile? Image { get; set; }
    public IFormFile? Banner_Image { get; set; }
}
public sealed class BlogUpdateForm : BlogForm { public int Id { get; set; } }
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
