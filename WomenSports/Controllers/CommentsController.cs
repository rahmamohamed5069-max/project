using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using WomenSports.Data;
using WomenSports.Models;
using WomenSports.Services;

namespace WomenSports.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CommentsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly AiModerationService _aiService;

        public CommentsController(AppDbContext context, AiModerationService aiService)
        {
            _context = context;
            _aiService = aiService;
        }

        // GET comments for a post
        [HttpGet("{postId}")]
        public async Task<IActionResult> GetComments(int postId)
        {
            var post = await _context.Posts.FindAsync(postId);
            if (post == null) return NotFound("Post not found");

            var comments = await _context.Comments
                .Include(c => c.User)
                .Where(c => c.PostId == postId && c.IsApproved)
                .Select(c => new
                {
                    c.Id,
                    c.Content,
                    c.CreatedAt,
                    Username = c.User.Username
                })
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return Ok(comments);
        }

        // POST add comment
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> AddComment([FromBody] CreateCommentDTO dto)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound("User not found");

            // Check if banned
            if (user.IsBanned && user.BannedUntil > DateTime.UtcNow)
                return Unauthorized(new
                {
                    message = $"Your account is banned until {user.BannedUntil}",
                    bannedUntil = user.BannedUntil
                });

            // Check if post exists
            var post = await _context.Posts.FindAsync(dto.PostId);
            if (post == null) return NotFound("Post not found");

            // Send to AI
            var (isHarmful, label, score) = await _aiService.AnalyzeComment(dto.Content);

            // Add logging to see what AI returns
            Console.WriteLine($"AI Label: '{label}', Score: '{score}'");

            if (isHarmful)
            {
                user.ViolationCount++;

                // تحذير عند 4 بس
                if (user.ViolationCount == 4)
                {
                    await _context.SaveChangesAsync();
                    return BadRequest(new
                    {
                        message = "Warning! If you continue posting inappropriate content your account will be banned",
                        isWarning = true,
                        isBanned = false
                    });
                }

                // Ban تلقائي عند 7
                if (user.ViolationCount >= 7)
                {
                    user.IsBanned = true;
                    user.BannedUntil = DateTime.UtcNow.AddDays(7);
                    user.BanCount++;

                    await _context.SaveChangesAsync();

                    return BadRequest(new
                    {
                        message = "Your account has been banned for 7 days",
                        isWarning = false,
                        isBanned = true,
                        bannedUntil = user.BannedUntil
                    });
                }

                // 1,2,3,5,6 → مش بينشر مفيش رسالة
                await _context.SaveChangesAsync();
                return BadRequest(new { });
            }

            // Clean → ينشر ✅
            var comment = new Comment
            {
                Content = dto.Content,
                PostId = dto.PostId,
                UserId = userId,
                IsApproved = true,
                HateSpeechScore = score
            };

            _context.Comments.Add(comment);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Comment added successfully",
                comment.Id,
                comment.Content,
                comment.CreatedAt
            });
        }
    }

    public class CreateCommentDTO
    {
        [Required(ErrorMessage = "Content is required")]
        [MinLength(3, ErrorMessage = "Comment must be at least 3 characters")]
        [MaxLength(500, ErrorMessage = "Comment must be less than 500 characters")]
        public string Content { get; set; } = string.Empty;

        [Required(ErrorMessage = "PostId is required")]
        public int PostId { get; set; }
    }
}