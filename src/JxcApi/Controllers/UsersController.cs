using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JxcApi.Data;
using JxcApi.Models;
using JxcApi.Models.DTOs;

namespace JxcApi.Controllers;

[ApiController, Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;
    public UsersController(AppDbContext db) { _db = db; }

    [HttpGet]
    public async Task<List<UserDto>> GetAll()
    {
        return await _db.Users
            .Include(u => u.Role)
            .OrderByDescending(u => u.Id)
            .Select(u => new UserDto
            {
                Id = u.Id,
                Username = u.Username,
                DisplayName = u.DisplayName,
                RoleId = u.RoleId,
                RoleName = u.Role != null ? u.Role.Name : null,
                IsActive = u.IsActive
            })
            .ToListAsync();
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var u = await _db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);
        if (u == null) return NotFound();
        return Ok(new UserDto
        {
            Id = u.Id,
            Username = u.Username,
            DisplayName = u.DisplayName,
            RoleId = u.RoleId,
            RoleName = u.Role != null ? u.Role.Name : null,
            IsActive = u.IsActive
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(UserRequest req)
    {
        var user = new User
        {
            Username = req.Username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            DisplayName = req.DisplayName,
            RoleId = req.RoleId,
            IsActive = req.IsActive
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var dto = new UserDto
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            RoleId = user.RoleId,
            IsActive = user.IsActive
        };
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, dto);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, UserRequest req)
    {
        var exist = await _db.Users.FindAsync(id);
        if (exist == null) return NotFound();

        exist.Username = req.Username;
        exist.DisplayName = req.DisplayName;
        exist.RoleId = req.RoleId;
        exist.IsActive = req.IsActive;

        if (!string.IsNullOrWhiteSpace(req.Password))
        {
            exist.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password);
        }

        await _db.SaveChangesAsync();
        return Ok(new UserDto
        {
            Id = exist.Id,
            Username = exist.Username,
            DisplayName = exist.DisplayName,
            RoleId = exist.RoleId,
            IsActive = exist.IsActive
        });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var u = await _db.Users.FindAsync(id);
        if (u == null) return NotFound();
        _db.Users.Remove(u);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
