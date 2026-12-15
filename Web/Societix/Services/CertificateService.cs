using System.Security.Cryptography;
using System.Text;
using Societix.Models;

namespace Societix.Services;

/// <summary>
/// Certificate issuance and verification.
///
/// DSA:
///   • Stack (array-backed) used to track the undo history of certificate issuances within
///     a single admin session. The admin can undo the last N issuances before committing.
///   • Hashing (SHA-256) for tamper-evident verification codes.
///
/// Computer Networking concept (Application layer): the verification endpoint is functionally
/// equivalent to a TLS certificate transparency log — it stores a cryptographic commitment
/// (hash) rather than the full certificate data, and verification is done by recomputing
/// the hash and comparing it.
/// </summary>
public sealed class CertificateService
{
    // ── Array-backed Stack for undo ───────────────────────────────────

    private readonly Certificate[] _undoStack;
    private int _top = -1;

    public CertificateService(int undoCapacity = 50)
    {
        _undoStack = new Certificate[undoCapacity];
    }

    /// <summary>Push a newly issued certificate onto the undo stack.</summary>
    public void Push(Certificate cert)
    {
        if (_top < _undoStack.Length - 1)
            _undoStack[++_top] = cert;
        // If the stack is full we silently drop the oldest — a circular behaviour would need
        // a full deque; for FYP purposes a bounded stack is correct and simpler.
    }

    /// <summary>Peek the last issued certificate (or null if the stack is empty).</summary>
    public Certificate? Peek() => _top >= 0 ? _undoStack[_top] : null;

    /// <summary>Pop the last issued certificate for undo.</summary>
    public Certificate? Pop() => _top >= 0 ? _undoStack[_top--] : null;

    public bool IsEmpty => _top < 0;

    // ── Verification code (SHA-256 hashing) ───────────────────────────

    /// <summary>
    /// Generates a deterministic 12-character hex verification code from the core certificate fields.
    /// Because the same inputs always produce the same hash, the code can be recomputed at any time
    /// for verification without storing a secret.
    /// </summary>
    public static string GenerateCode(string studentId, int societyId, string title, DateTime issuedAt)
    {
        var raw = $"{studentId}|{societyId}|{title.Trim().ToLowerInvariant()}|{issuedAt:yyyyMMddHHmm}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        // Take first 6 bytes → 12 hex chars
        return Convert.ToHexString(bytes.AsSpan(0, 6));
    }

    /// <summary>Verifies that a certificate's stored code matches its data (tamper detection).</summary>
    public static bool Verify(Certificate cert)
    {
        var expected = GenerateCode(cert.StudentId, cert.SocietyId, cert.Title, cert.IssuedAt);
        return string.Equals(expected, cert.VerificationCode, StringComparison.OrdinalIgnoreCase)
               && !cert.IsRevoked;
    }
}
