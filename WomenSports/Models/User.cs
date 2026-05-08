namespace WomenSports.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "User"; // User or Admin
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<Post> Posts { get; set; } = new List<Post>();
        public ICollection<Comment> Comments { get; set; } = new List<Comment>();
        public int ViolationCount { get; set; } = 0;
        public bool IsBanned { get; set; } = false;
        public DateTime? BannedUntil { get; set; }
        public string? Bio { get; set; }
        public string? FavoriteSports { get; set; }
        public int BanCount { get; set; } = 0;
        public string? PhoneNumber { get; set; }
        public string? ProfileImageUrl { get; set; }
        public ICollection<Like> Likes { get; set; } = new List<Like>();
    }
}