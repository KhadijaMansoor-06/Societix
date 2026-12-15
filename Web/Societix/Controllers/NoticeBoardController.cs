using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Societix.Data;
using Societix.Models;
using Societix.Services;

namespace Societix.Controllers;

[Authorize]
public class NoticeBoardController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;

    public NoticeBoardController(UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        _users = users;
        _db = db;
    }

    // ── LIST posts for a society ───────────────────────────────────────
    public async Task<IActionResult> Index(int societyId, string? tag)
    {
        var society = await _db.Societies.FindAsync(societyId);
        if (society == null) return NotFound();

        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        bool isMember = User.IsInRole("Admin")
            ? await _db.Societies.AnyAsync(s => s.Id == societyId && s.AdminUserId == uid)
            : await _db.MembershipApplications.AnyAsync(a =>
                a.SocietyId == societyId && a.StudentId == uid && a.Status == "Accepted");

        var query = _db.NoticePosts
            .Include(p => p.Author)
            .Include(p => p.Comments)
            .Where(p => p.SocietyId == societyId && !p.IsFiltered);

        if (!string.IsNullOrWhiteSpace(tag))
            query = query.Where(p => p.Tag == tag);

        var posts = await query
            .OrderByDescending(p => p.IsPinned)
            .ThenByDescending(p => p.CreatedAt)
            .ToListAsync();

        ViewData["Crumb"] = $"{society.Name} — Notice Board";
        return View(new NoticeBoardViewModel
        {
            Posts = posts,
            Society = society,
            CanPost = isMember,
            FilterTag = tag
        });
    }

    // ── VIEW single post with threaded comments ────────────────────────
    public async Task<IActionResult> Post(int id)
    {
        var post = await _db.NoticePosts
            .Include(p => p.Author)
            .Include(p => p.Society)
            .Include(p => p.Comments)
                .ThenInclude(c => c.Author)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (post == null) return NotFound();

        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        bool isMember = User.IsInRole("Admin")
            ? await _db.Societies.AnyAsync(s => s.Id == post.SocietyId && s.AdminUserId == uid)
            : await _db.MembershipApplications.AnyAsync(a =>
                a.SocietyId == post.SocietyId && a.StudentId == uid && a.Status == "Accepted");

        // Build linked-list comment tree
        var tree = BuildCommentTree(post.Comments.ToList());

        ViewData["Crumb"] = "Notice Board Post";
        return View(new NoticePostDetailViewModel
        {
            Post = post,
            CommentTree = tree,
            CanComment = isMember
        });
    }

    // ── CREATE post ────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePost(int societyId, string title, string body, string tag)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
        {
            TempData["Error"] = "Title and body are required.";
            return RedirectToAction(nameof(Index), new { societyId });
        }

        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // Content filter (Infix→Postfix evaluation under the hood)
        var (filtered, reason) = ContentFilterService.Check(body);

        var post = new NoticePost
        {
            SocietyId = societyId,
            AuthorId = uid,
            Title = title.Trim(),
            Body = body.Trim(),
            Tag = tag ?? "General",
            IsFiltered = filtered,
            FilterReason = reason,
            IsPinned = false
        };

        _db.NoticePosts.Add(post);
        await _db.SaveChangesAsync();

        TempData[filtered ? "Error" : "Success"] = filtered
            ? $"Post held for review: {reason}"
            : "Post published.";

        return RedirectToAction(nameof(Index), new { societyId });
    }

    // ── ADD COMMENT ────────────────────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int postId, string body, int? parentCommentId)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            TempData["Error"] = "Comment cannot be empty.";
            return RedirectToAction(nameof(Post), new { id = postId });
        }

        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var (filtered, reason) = ContentFilterService.Check(body);
        if (filtered)
        {
            TempData["Error"] = $"Comment blocked: {reason}";
            return RedirectToAction(nameof(Post), new { id = postId });
        }

        _db.NoticeComments.Add(new NoticeComment
        {
            PostId = postId,
            ParentCommentId = parentCommentId,
            AuthorId = uid,
            Body = body.Trim()
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Comment posted.";
        return RedirectToAction(nameof(Post), new { id = postId });
    }

    // ── ADMIN: pin / delete post ───────────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> TogglePin(int id)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        var post = await _db.NoticePosts.FirstOrDefaultAsync(p => p.Id == id && p.SocietyId == society!.Id);
        if (post != null) { post.IsPinned = !post.IsPinned; await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index), new { societyId = post?.SocietyId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeletePost(int id)
    {
        var adminUser = (await _users.GetUserAsync(User))!;
        var society = await _db.Societies.FirstOrDefaultAsync(s => s.AdminUserId == adminUser.Id);
        var post = await _db.NoticePosts.FirstOrDefaultAsync(p => p.Id == id && p.SocietyId == society!.Id);
        if (post != null)
        {
            int sid = post.SocietyId;
            _db.NoticePosts.Remove(post);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Post deleted.";
            return RedirectToAction(nameof(Index), new { societyId = sid });
        }
        return RedirectToAction(nameof(Index), new { societyId = 0 });
    }

    // ── Build linked-list comment tree ─────────────────────────────────
    private static List<CommentNode> BuildCommentTree(List<NoticeComment> all)
    {
        // Build nodes indexed by id
        var nodeMap = all.ToDictionary(c => c.Id, c => new CommentNode { Comment = c });

        var roots = new List<CommentNode>();
        // Wire Next (sibling) and FirstChild (first reply) using linked-list pointers
        var childrenByParent = all
            .Where(c => c.ParentCommentId.HasValue)
            .GroupBy(c => c.ParentCommentId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.CreatedAt).ToList());

        foreach (var (parentId, children) in childrenByParent)
        {
            if (!nodeMap.TryGetValue(parentId, out var parentNode)) continue;
            var childNodes = children.Select(c => nodeMap[c.Id]).ToList();
            parentNode.FirstChild = childNodes[0];
            for (int i = 0; i < childNodes.Count - 1; i++)
                childNodes[i].Next = childNodes[i + 1];
        }

        // Collect root comments (no parent) and wire their Next pointers
        var rootComments = all.Where(c => !c.ParentCommentId.HasValue)
            .OrderBy(c => c.CreatedAt).ToList();
        for (int i = 0; i < rootComments.Count; i++)
        {
            roots.Add(nodeMap[rootComments[i].Id]);
            if (i < rootComments.Count - 1)
                nodeMap[rootComments[i].Id].Next = nodeMap[rootComments[i + 1].Id];
        }

        return roots;
    }
}
