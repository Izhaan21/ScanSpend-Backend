using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ExpenseTrackerAPI.Data;
using ExpenseTrackerAPI.Models;
using ExpenseTrackerAPI.DTOs;
using Google.Apis.Auth;

namespace ExpenseTrackerAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        public AuthController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // Only the address is needed at this stage. No pending user row or password is stored.
        [HttpPost("register/request-code"), RequestSizeLimit(4096)]
        public IActionResult RequestSignupCode(RecoveryRequest input, [FromServices] RecoveryWorker worker)
        {
            if (!PasswordRecoveryController.ValidEmail(input.Email)) return BadRequest();
            if (!worker.Configured) return StatusCode(503);
            if (!worker.Enqueue(input.Email.Trim(), signup: true)) return StatusCode(429);
            return Accepted(new { message = "If eligible, check your email for a signup code." });
        }

        // Serialize inserts from both sign-up methods on this single-instance service.
        private static readonly SemaphoreSlim CreationGate = new(1, 1);

        [HttpPost("register"), RequestSizeLimit(4096)]
        public async Task<IActionResult> Register(UserRegisterDto request, [FromServices] RecoveryWorker worker)
        {
            if (!PasswordRecoveryController.ValidEmail(request.Email)
                || string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6
                || request.Password.Contains('\0') || System.Text.Encoding.UTF8.GetByteCount(request.Password) > 72
                || request.Code is not { Length: 8 } || !request.Code.All(char.IsAsciiDigit))
                return BadRequest();

            var verified = worker.SignupCodes.Consume(request.Email.Trim(), request.Code);
            if (verified is null) return BadRequest("Invalid or expired signup code.");
            var hash = BCrypt.Net.BCrypt.HashPassword(request.Password);
            await CreationGate.WaitAsync();
            try
            {
                if (await _context.Users.AnyAsync(u => u.Email == verified.Email))
                    return Conflict("Account already exists. Please sign in.");
                _context.Users.Add(new User { Email = verified.Email, PasswordHash = hash });
                await _context.SaveChangesAsync();
                return Ok("User registered successfully!");
            }
            finally { CreationGate.Release(); }
        }

        // POST: api/auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login(UserLoginDto request)
        {
            // 1. Find the user in the database
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == request.Email);
            if (user == null)
            {
                return BadRequest("Invalid email or password.");
            }

            // 2. Verify if the raw password matches the scrambled password in the database
            if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            {
                return BadRequest("Invalid email or password.");
            }

            // 3. Generate the JWT security token
            string token = CreateToken(user);

            // 4. Return the token to the client
            return Ok(new { Token = token });
        }


        // POST: api/auth/google
        // Accepts a Google ID Token from Flutter, verifies it with Google,
        // then finds or creates a user in MySQL and returns our custom JWT.
        [HttpPost("google")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginDto request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_configuration["Google:WebClientId"])) return StatusCode(503);
                // Step 1: Verify the ID Token with Google's servers
                // The audience must match our Web Client ID from Google Cloud Console
                var validationSettings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { _configuration["Google:WebClientId"] }
                };

                // This call contacts Google and throws an exception if the token is invalid
                var payload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken, validationSettings);

                // Step 2: Extract user info from the verified payload
                var email = payload.Email;
                if (!payload.EmailVerified || !PasswordRecoveryController.ValidEmail(email)
                    || (!email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase)
                        && string.IsNullOrWhiteSpace(payload.HostedDomain)))
                    return Unauthorized(new { Error = "Use email verification for this address." });
                var name = payload.Name ?? email;
                User user;
                await CreationGate.WaitAsync();
                try
                {
                    var found = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
                    if (found != null && !string.Equals(found.Email, email, StringComparison.OrdinalIgnoreCase))
                        return Unauthorized();
                    user = found ?? new User
                    {
                        Email = email,
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString())
                    };
                    if (found == null)
                    {
                        _context.Users.Add(user);
                        await _context.SaveChangesAsync();
                    }
                }
                finally { CreationGate.Release(); }

                // Step 4: Generate and return our custom JWT token
                string token = CreateToken(user);
                return Ok(new { Token = token, Email = email, Name = name });
            }
            catch (InvalidJwtException)
            {
                // Google said the token is invalid (expired, tampered, wrong audience)
                return Unauthorized(new { Error = "Invalid Google ID Token." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = $"Google login failed: {ex.Message}" });
            }
        }

        private string CreateToken(User user)
        {
            // Read settings from appsettings.json
            var keyString = _configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT Key is missing.");
            var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(keyString));
            var creds = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

            // Create claims (pieces of data embedded inside the token)
            var claims = new List<System.Security.Claims.Claim>
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id.ToString()),
                new System.Security.Claims.Claim("pwd_ver", SessionStamp.For(keyString, user.PasswordHash)),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Email, user.Email)
            };

            // Setup the token structure
            var tokenDescriptor = new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
            {
                Subject = new System.Security.Claims.ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddDays(7), // Token valid for 7 days
                SigningCredentials = creds,
                Issuer = _configuration["Jwt:Issuer"],
                Audience = _configuration["Jwt:Audience"]
            };

            var tokenHandler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
            var token = tokenHandler.CreateToken(tokenDescriptor);

            return tokenHandler.WriteToken(token);
        }
    }
}
