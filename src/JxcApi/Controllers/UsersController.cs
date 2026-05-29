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
        if (string.IsNullOrWhiteSpace(req.Username))
            return BadRequest(new { message = "用户名不能为空" });

        if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            return BadRequest(new { message = "密码至少6个字符" });

        if (await _db.Users.AnyAsync(u => u.Username == req.Username))
            return BadRequest(new { message = "用户名已存在" });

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

        if (string.IsNullOrWhiteSpace(req.Username))
            return BadRequest(new { message = "用户名不能为空" });
        if (req.Username != exist.Username && await _db.Users.AnyAsync(u => u.Username == req.Username))
            return BadRequest(new { message = "用户名已存在" });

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

        // 保护：防止删除最后一个管理员账号
        var adminRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == "管理员");
        var isLastAdmin = adminRole != null && u.RoleId == adminRole.Id
            && await _db.Users.CountAsync(u2 => u2.RoleId == adminRole.Id && u2.IsActive) <= 1;
        if (isLastAdmin)
            return BadRequest(new { message = "不能删除最后一个管理员账号。" });

        _db.Users.Remove(u);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}