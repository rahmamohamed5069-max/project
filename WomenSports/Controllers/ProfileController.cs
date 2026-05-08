using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WomenSports.Data;
using WomenSports.DTOs;

namespace WomenSports.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ProfileController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ProfileController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetProfile()
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

            var user = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => new ProfileDTO
                {
                    Username = u.Username,
                    Email = u.Email,
                    Bio = u.Bio,
                    FavoriteSports = u.FavoriteSports,
                    PhoneNumber = u.PhoneNumber,
                    ProfileImageUrl = u.ProfileImageUrl,
                    CreatedAt = u.CreatedAt,
                    CommentCount = u.Comments.Count,
                    ViolationCount = u.ViolationCount,
                    IsBanned = u.IsBanned
                })
                .FirstOrDefaultAsync();

            if (user == null) return NotFound("User not found");

            return Ok(user);
        }

        [HttpPut]
        public async Task<IActionResult> UpdateProfile(UpdateProfileDTO dto)
        {
            var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound("User not found");

            // منع التعديل لو محظور
            if (user.IsBanned && user.BannedUntil > DateTime.UtcNow)
                return Unauthorized(new
                {
                    message = $"Your account is banned until {user.BannedUntil}",
                    bannedUntil = user.BannedUntil
                });

            // Check email
            if (!string.IsNullOrEmpty(dto.Email) && dto.Email != user.Email)
            {
                var emailExists = await _context.Users.AnyAsync(u => u.Email == dto.Email);
                if (emailExists) return BadRequest("Email already exists");
            }

            // Check username
            if (!string.IsNullOrEmpty(dto.Username) && dto.Username != user.Username)
            {
                var usernameExists = await _context.Users.AnyAsync(u => u.Username == dto.Username);
                if (usernameExists) return BadRequest("Username already exists");
            }

            // Update fields
            user.Bio = dto.Bio ?? user.Bio;
            user.FavoriteSports = dto.FavoriteSports ?? user.FavoriteSports;
            if (!string.IsNullOrEmpty(dto.Username)) user.Username = dto.Username;
            if (!string.IsNullOrEmpty(dto.Email)) user.Email = dto.Email;
            if (!string.IsNullOrEmpty(dto.PhoneNumber)) user.PhoneNumber = dto.PhoneNumber;
            if (!string.IsNullOrEmpty(dto.ProfileImageUrl)) user.ProfileImageUrl = dto.ProfileImageUrl;

            // Update password
            if (!string.IsNullOrEmpty(dto.Password))
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password);

            await _context.SaveChangesAsync();

            return Ok("Profile updated successfully");
        }
    }
}