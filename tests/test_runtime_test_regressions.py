from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(rel: str) -> str:
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def test_aes_gcm_tests_accept_derived_cryptographic_exceptions():
    text = read("tests/InsightKeyHaven.Security.Tests/AesGcmCipherTests.cs")
    assert "Assert.ThrowsExactly<CryptographicException>" not in text
    assert text.count("Assert.Throws<CryptographicException>") == 3


def test_sqlite_short_lived_connections_disable_pooling_and_shared_cache():
    offenders = []
    for rel in [
        "src/InsightKeyHaven.Storage/VaultDatabaseInitializer.cs",
        "src/InsightKeyHaven.Storage/EncryptedItemRepository.cs",
    ]:
        text = read(rel)
        if "Pooling=False" not in text:
            offenders.append(f"{rel}: Pooling=False missing")
        if "Cache=Shared" in text:
            offenders.append(f"{rel}: Cache=Shared still enabled")
    assert not offenders, "\n".join(offenders)
