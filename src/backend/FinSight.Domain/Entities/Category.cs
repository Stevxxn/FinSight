
using FinSight.Domain.Common;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;

namespace FinSight.Domain.Entities;

public sealed class Category : AuditableEntity
{
    public Guid UserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public CategoryType Type { get; private set; }

    public bool IsSystem { get; private set; }

    public bool IsActive { get; private set; } = true;

    private Category()
    {
    }

    public Category(
        Guid userId,
        string name,
        CategoryType type,
        bool isSystem = false)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException(
                "Category must belong to a valid user.");
        }

        ValidateName(name);

        if (!Enum.IsDefined(type))
        {
            throw new DomainException(
                "Invalid category type.");
        }

        UserId = userId;
        Name = name.Trim();
        Type = type;
        IsSystem = isSystem;
        IsActive = true;
    }

    public void Rename(string name)
    {
        ValidateName(name);

        Name = name.Trim();

        MarkAsUpdated();
    }

    public void Deactivate()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;

        MarkAsUpdated();
    }

    public void Activate()
    {
        if (IsActive)
        {
            return;
        }

        IsActive = true;

        MarkAsUpdated();
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException(
                "Category name is required.");
        }

        if (name.Trim().Length > 100)
        {
            throw new DomainException(
                "Category name cannot exceed 100 characters.");
        }
    }
}
