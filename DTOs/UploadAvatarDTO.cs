namespace Auth.API.DTOs
{
    public class UploadAvatarDTO
    {
        public string UserId { get; set; }
        public IFormFile File { get; set; }
    }
}
