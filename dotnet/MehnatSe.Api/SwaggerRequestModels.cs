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
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("short_description")] public string? ShortDescription { get; set; }
    [JsonPropertyName("full_description")] public string? FullDescription { get; set; }
    [JsonPropertyName("teacher_name")] public string? TeacherName { get; set; }
    [JsonPropertyName("last_updated")] public string? LastUpdated { get; set; }
    [JsonPropertyName("review_start")] public string? ReviewStart { get; set; }
    [JsonPropertyName("price")] public string? Price { get; set; }
    [JsonPropertyName("image")] public IFormFile? Image { get; set; }
}
public sealed class CourseUpdateForm : CourseForm
{
    [JsonPropertyName("id")] public int Id { get; set; }
}
public sealed class IdForm
{
    [JsonPropertyName("id")] public int Id { get; set; }
}
public sealed class LectureForm
{
    [JsonPropertyName("user_id")] public int UserId { get; set; }
    [JsonPropertyName("course_id")] public int CourseId { get; set; }
    [JsonPropertyName("section_id")] public int SectionId { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("lecture_type")] public string LectureType { get; set; } = "";
    [JsonPropertyName("thumbnail")] public IFormFile? Thumbnail { get; set; }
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
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("short_description")] public string? ShortDescription { get; set; }
    [JsonPropertyName("full_description")] public string? FullDescription { get; set; }
    [JsonPropertyName("image")] public IFormFile? Image { get; set; }
}
public sealed class ServiceUpdateForm : ServiceForm
{
    [JsonPropertyName("id")] public int Id { get; set; }
}
public class BlogForm
{
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("author")] public string Author { get; set; } = "";
    [JsonPropertyName("badge")] public string? Badge { get; set; }
    [JsonPropertyName("short_description")] public string? ShortDescription { get; set; }
    [JsonPropertyName("full_description")] public string? FullDescription { get; set; }
    [JsonPropertyName("published_date")] public string? PublishedDate { get; set; }
    [JsonPropertyName("image")] public IFormFile? Image { get; set; }
    [JsonPropertyName("banner_image")] public IFormFile? BannerImage { get; set; }
}
public sealed class BlogUpdateForm : BlogForm
{
    [JsonPropertyName("id")] public int Id { get; set; }
}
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
