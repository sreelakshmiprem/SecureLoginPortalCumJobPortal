using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SecureLoginPortal.Entity;
using SecureLoginPortal.Entity.Dto;
using SecureLoginPortal.Entity.Models;
using SecureLoginPortal.Services.Repository;


// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace SecureLoginPortal.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly IAuthRepository _repository;
        private readonly IEmailService _emailService;
        private readonly IConfiguration _config;
        private readonly UserAccountContext _context;

        public UserController(IAuthRepository repository, IEmailService emailService, IConfiguration configuration, UserAccountContext context)
        {
            _repository = repository;
            _emailService = emailService;
            _config = configuration;
            _context = context;
        }
         
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] UserRegistrationDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);
            if (!Enum.TryParse<UserRole>(request.Role,true, out var role))
                return BadRequest(new { Message = "Invalid role provided" });

            
            var user = new UserAccount
            {
                UserName = request.UserName,
                PasswordHash = request.Password, // hashed inside repository
                Role = role,
                AccountStatus = ProfileStatus.Active.ToString()
            };

            var (success, message) = await _repository.RegisterUser(user);

            if (!success)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }

        
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var (success, user, message) = await _repository.AuthenticateUser(request.UserName, request.Password);

                if (!success || user == null)
                {
                    return Unauthorized(new { Message = message });
                }
               
                var claims = new List<Claim>
                {
                    new Claim("username", user.UserName),
                    new Claim("role", user.Role.ToString()),
                    new Claim(ClaimTypes.Role, user.Role.ToString()),
                    new Claim("userId", user.UserId.ToString())
                };
                var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["JWT:Secret"]!));
                var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
                var token = new JwtSecurityToken(
                  issuer: _config["JWT:ValidIssuer"],
                  audience: _config["JWT:ValidAudience"],
                  claims: claims,
                  expires: DateTime.UtcNow.AddMinutes(Convert.ToDouble(_config["JWT:TokenValidityInMinutes"])),
                  signingCredentials: creds);
                var tokenHandler = new JwtSecurityTokenHandler
                {
                    MapInboundClaims = false
                };

                var tokenString = tokenHandler.WriteToken(token);
                var refreshToken = Guid.NewGuid().ToString();
                user.RefreshToken = refreshToken;
                user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(Convert.ToDouble(_config["JWT:RefreshTokenValidityInDays"]));
                _context.UserAccounts.Update(user);
                await _context.SaveChangesAsync();

                Response.Cookies.Append("access_token", tokenString, new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true, 
                    SameSite = SameSiteMode.Strict,
                    Expires = DateTimeOffset.UtcNow.AddMinutes(Convert.ToDouble(_config["JWT:TokenValidityInMinutes"]))
                });

                return Ok(new
                {
                    message = "Login successful",
                    token = tokenString,
                    refreshToken,
                    user = new
                    {
                        user.UserId,
                        user.UserName,
                        user.Role,
                        user.AccountStatus
                    }
                });
            }
            catch (Exception ex)
            {
                return Unauthorized(new { Message = ex.Message });
            }
        }

        [HttpPost("request-reset-password")]
        public async Task<IActionResult> RequestResetPassword([FromBody] RequestPasswordReset request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await _repository.GetUserByUsername(request.UserName);
            if (user == null)
                return BadRequest(new { Message = "User not found." });
            if (user.AccountStatus == ProfileStatus.Locked.ToString())
            {
                return BadRequest(new { Message = "Cannot reset password for a locked account. Please contact support." });
            }

                var claims = new List<Claim>
            {
                new Claim("username", request.UserName),
                new Claim("role","User")
            };
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["JWT:Secret"]!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _config["JWT:ValidIssuer"],
                audience: _config["JWT:ValidAudience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(10),
                signingCredentials: creds
            );

            var jwtToken = new JwtSecurityTokenHandler().WriteToken(token);

            // reset link to frontend with token
            var resetLink = $"http://localhost:4200/forgetPassword?token={jwtToken}";

            var subject = "Password Reset Link";
            var body = $@"
                <div style='font-family: Arial, sans-serif; color: #333;'>
                    <h2>Hello {request.UserName},</h2>
                    <p>We received a request to reset your password. Click the button below to set a new password:</p>
                    <br/>
                    <a href='{resetLink}' 
                       style='display:inline-block;padding:12px 20px;font-size:16px;
                              color:#fff;background-color:#007bff;text-decoration:none;
                              border-radius:5px;'>Reset Password</a>
                    <br/><br/>
                    <p>If you did not request this, you can safely ignore this email.</p>
                    <p>For security reasons, this link will expire in 2 minutes.</p>
                    <br/>
                    <p>Best regards,</p>
                    <p><strong>Job Portal Team</strong></p>
                    <p><strong>Contact us ☎️: 9497976005</strong></p>
                </div>";
            Response.Cookies.Append("token", jwtToken, new CookieOptions
            {
                HttpOnly = true,   
                Secure = true,     
                SameSite = SameSiteMode.Strict,
                Expires = DateTime.UtcNow.AddMinutes(10)
            });
            await _emailService.SendEmail(request.UserName, subject, body);

            return Ok(new { Message = "Reset link sent to email.", token=jwtToken });
        }

        
        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] UpdatePasswordDto request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Directly update the password
            var (success, message) = await _repository.ResetPassword(request.UserName, request.NewPassword);
            if (!success)
                return BadRequest(new { Message = message });

            // confirmation email
            var subject = "Password Reset Successful";
            var body = $@"
        <div style='font-family: Arial, sans-serif; color: #333;'>
            <h2>Hello {request.UserName},</h2>
            <p>Your password has been successfully reset.</p>
            <p>If you did not perform this action, please contact our support team immediately.</p>
            <br/>
            <p>Wishing you a secure and smooth experience!</p>
            <p><strong>Job Portal Team</strong></p>
            <p><strong>Contact us ☎️: 9497976005</strong></p>
        </div>";

            await _emailService.SendEmail(request.UserName, subject, body);

            return Ok(new { Message = "Password reset successful." });
        }
       
        [HttpGet("my-menus")]
        [Authorize]  
        public async Task<IActionResult> GetMenusForUser()
        {
           var roleClaim = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;
          if (roleClaim == null)
                return Unauthorized(new { Message = "Role not found in token" });

            if (!Enum.TryParse<UserRole>(roleClaim, out var userRole))
                return BadRequest(new { Message = "Invalid role" });

            
            var menus = await _context.MenuRoleMappings
                .Where(m => m.Role == userRole && m.HasAccess)
                .Select(m => new
                {
                    m.MenuOptions!.MenuId,
                    m.MenuOptions.MenuName,
                    m.MenuOptions.MenuPath
                })
                .ToListAsync();

            return Ok(menus);
        }


        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] string userName)
         {
            Response.Cookies.Delete("access_token");

            var user = await _context.UserAccounts.FirstOrDefaultAsync(u => u.UserName == userName);
            if (user != null)
            {
                user.RefreshToken = null;
                user.RefreshTokenExpiryTime = null;

                _context.UserAccounts.Update(user);
                await _context.SaveChangesAsync();
            }

            return Ok(new { message = "Logged out successfully" });
        }
        [HttpPost("Unlock-lockedAccount")]
        public async Task<IActionResult> UnlockAccount([FromBody] string userName)
        {
            if (string.IsNullOrWhiteSpace(userName))
                return BadRequest(new { Message = "Username is required." });

            var (success, message) = await _repository.UnlockUser(userName);

            if (!success)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }
        [HttpGet("LockedAccounts")]
        public async Task<IActionResult> LockedUser()
        {
            var lockedusers = await _repository.GetAllLockeduser();
            return Ok(lockedusers);
        }


    }
}
   