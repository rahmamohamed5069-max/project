using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WomenSports.Data;

namespace WomenSports.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AdminController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AdminController(AppDbContext context)
        {
            _context = context;
        }

        // GET stats
        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var categoryStats = await _context.Posts
                .GroupBy(p => p.Category)
                .Select(g => new { category = g.Key, count = g.Count() })
                .ToListAsync();

            var stats = new
            {
                TotalUsers = await _context.Users.CountAsync(u => u.Role != "Admin"),
                TotalPosts = await _context.Posts.CountAsync(),
                TotalComments = await _context.Comments.CountAsync(),
                TotalLikes = await _context.Likes.CountAsync(),
                HateSpeechDetected = await _context.Comments.CountAsync(c => !c.IsApproved),
                CategoryDistribution = categoryStats
            };

            return Ok(stats);
        }

        // GET all users
        [HttpGet("users")]
        public async Task<IActionResult> GetUsers()
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var users = await _context.Users
                .Select(u => new
                {
                    u.Id,
                    u.Username,
                    u.Email,
                    u.Role,
                    u.ViolationCount,
                    u.BanCount,
                    u.IsBanned,
                    u.BannedUntil,
                    u.CreatedAt,
                    CommentCount = u.Comments.Count
                })
                .OrderByDescending(u => u.ViolationCount)
                .ToListAsync();

            return Ok(users);
        }

        // GET hate speech comments
        [HttpGet("hate-speech")]
        public async Task<IActionResult> GetHateSpeech()
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var comments = await _context.Comments
                .Include(c => c.User)
                .Include(c => c.Post)
                .Where(c => !c.IsApproved)
                .Select(c => new
                {
                    c.Id,
                    c.Content,
                    c.HateSpeechScore,
                    c.CreatedAt,
                    User = c.User.Username,
                    Post = c.Post.Title
                })
                .OrderByDescending(c => c.HateSpeechScore)
                .ToListAsync();

            return Ok(comments);
        }

        // Ban user
        [HttpPut("ban/{userId}")]
        public async Task<IActionResult> BanUser(int userId)
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound("User not found");

            user.IsBanned = true;
            user.BannedUntil = DateTime.UtcNow.AddDays(7);
            user.BanCount++;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = $"User {user.Username} banned until {user.BannedUntil}",
                banCount = user.BanCount
            });
        }

        // Unban user
        [HttpPut("unban/{userId}")]
        public async Task<IActionResult> UnbanUser(int userId)
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound("User not found");

            user.IsBanned = false;
            user.BannedUntil = null;

            await _context.SaveChangesAsync();

            return Ok($"User {user.Username} unbanned successfully");
        }

        // Delete user
        [HttpDelete("user/{userId}")]
        public async Task<IActionResult> DeleteUser(int userId)
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound("User not found");

            if (user.Role == "Admin")
                return BadRequest("Cannot delete admin account");

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            return Ok($"User {user.Username} deleted successfully");
        }

        // Delete comment
        [HttpDelete("comment/{commentId}")]
        public async Task<IActionResult> DeleteComment(int commentId)
        {
            var userRole = User.FindFirst(ClaimTypes.Role)?.Value;
            if (userRole != "Admin") return Forbid();

            var comment = await _context.Comments.FindAsync(commentId);
            if (comment == null) return NotFound("Comment not found");

            _context.Comments.Remove(comment);
            await _context.SaveChangesAsync();

            return Ok("Comment deleted successfully");
        }
    }
}