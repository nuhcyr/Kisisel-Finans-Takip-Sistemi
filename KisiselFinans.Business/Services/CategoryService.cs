using KisiselFinans.Core.Common;
using KisiselFinans.Core.Entities;
using KisiselFinans.Core.Enums;
using KisiselFinans.Data.Context;
using Microsoft.EntityFrameworkCore;

namespace KisiselFinans.Business.Services;

public class CategoryService
{
    private readonly AppDbContext _context;

    public CategoryService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<Category>> GetCategoriesAsync(CategoryType? type = null, bool onlyActive = true)
    {
        var query = _context.Categories.AsNoTracking().AsQueryable();

        if (type.HasValue)
            query = query.Where(c => c.CategoryType == type.Value);

        if (onlyActive)
            query = query.Where(c => c.IsActive);

        return await query
            .OrderBy(c => c.CategoryType)
            .ThenBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<Category> CreateCategoryAsync(Category category)
    {
        if (string.IsNullOrWhiteSpace(category.Name))
            throw new DomainException("Kategori adı boş bırakılamaz.");

        category.Name = category.Name.Trim();

        var exists = await _context.Categories.AnyAsync(c =>
            c.CategoryType == category.CategoryType &&
            c.Name.ToLower() == category.Name.ToLower());

        if (exists)
            throw new DomainException($"'{category.Name}' adında bir kategori zaten mevcut.");

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        return category;
    }
}
