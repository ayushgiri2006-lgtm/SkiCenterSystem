using System;

namespace SkiCenterSystem.Models;

// Användarkonto (komplettering). Lagras i tabellen Users.
public class User
{
    public int UserId { get; set; }

    public string Username { get; set; } = "";

    // Lösenordet sparas bara som hash, aldrig i klartext.
    public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; }

    public string FullName { get; set; } = "";

    public string Email { get; set; } = "";

    // Inaktiva konton kan inte logga in men finns kvar i historiken.
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime? UpdatedAt { get; set; }

    public DateTime? LastLoginAt { get; set; }
}