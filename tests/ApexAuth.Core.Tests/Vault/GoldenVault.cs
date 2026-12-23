namespace ApexAuth.Core.Tests.Vault;

// Made-up accounts at a token KDF cost. Never regenerate this to make a test pass.
internal static class GoldenVault
{
    public const string Password = "golden vault password";
    // Opens JsonV3 only.
    public const string Phrase = "ozone drill grab fiber curtain grace pudding thank cruise elder eight picnic";
    public static readonly byte[] Signature = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();

    public static readonly string Accounts = """
        11111111-1111-1111-1111-111111111111|GitHub|test@example.com|3132333435363738393031323334353637383930|Totp|Sha1|6|30|0|2026-01-02T03:04:05.0000000Z
        22222222-2222-2222-2222-222222222222|Ünïcödé 日本||007F80FF|Hotp|Sha512|8|60|42|2026-01-02T03:04:05.0000000Z
        """.ReplaceLineEndings("\n");

    public const string JsonV2 = """
        {
          "app": "ApexAuth",
          "version": 2,
          "slots": {
            "password": {
              "kdf": "argon2id",
              "memoryKiB": 64,
              "passes": 1,
              "lanes": 1,
              "salt": "Am4OCItU3Mq3zV1u/GgOLA==",
              "nonce": "pxfj//Au/qIbOwDGs1POvs3WMqW8fa45",
              "wrappedKey": "O02RhTw/J6z0rJ9dujjtAsOAObgHq9cWj31Biihs/XVWLat70XYq4JJtFxQ89eK+"
            },
            "hello": {
              "kdf": "hkdf-sha256",
              "challenge": "l99SYdjBZ2QhtBaioGSqXshTZqw1rv1lSM0eJ7bkQ98=",
              "nonce": "uvsYPy0FaRazxotHngOjXqH13Pc9abbj",
              "wrappedKey": "FWltomlW/iNHiFypiTD/V80cBnorc6SP280GQaIbQ50hQC1xJTynZmr2xs9vFQXo"
            }
          },
          "payload": {
            "nonce": "8WY+yNgz7sHDVC4X94FDaIqo6bzest+c",
            "ciphertext": "knEgnIwrid1FixEUS1jq6r0hvFVCVbh9/p3l5NQLev1LvRQ0oDgSAffv3RdMxTs/RzPJ8pNcEQ6r27nDKj+nLJRB1YQoY/sFz/IAUUvcrPBZB67581m78DqHqfWaXPZNrHJzOkzNSyoeKNT+CdFVYL6wJcKhtasQ60avcPt6PKeDVEOPeZW/2i9pyIgIsQfRf+/L7fNsNbTXCHJvayAR/ivML8wH1R8DTfoi04Rxv+JipeigVPUNjY6ZTTN2IsUo+aW6nW5DvhUWB527MPI0XG5FScXTiI9JcR8vjexlcdnTBV5E2s+eXxTmax+WUltRTzK/JUd6Bl4gQNBIKtLBsoTKnHRDwTSYgl+Le/NUOOVTHjVsjiDmOaCW+19xZQIjJt/jYWOyyWGJLp2YtP9SsAy6CRAbSG6tZDoaTdRgGHpP5quO8qxU+RBpxR7fBxkMR/ciZ7Nbg1ZAakrj8cXuNiIRJFGTzvvaOUhuN9WxvcfEqUiSHy1zjdaP15AbuMmEBMiP7tki5n2ZLsF1ZkoVMJscO5cL4PwVBvJeN4FEK2d/X8lvs/V1oG3ySKVisxWF0jcVEUM9Dz7P1FyBbYXfD5Vum6cCOUH83RPp+dd4fhxkiiavqMUF0ryZaZ3rzOTkjh0+EvoY7KRdB1i4r3IB8i66lP5p3Zec5pCRlTU5LMZSc8q0eLwdbx5Prw/kQJ1N0X4c+qVKfT3DGYOARL0ylalNYjhIlUYkiBbpCE6SweSBOyaf2EGfAW5B9SuPIQFWeYlEVy2A7p0U0rGYUvXAOn2wOsDTUrg0LRumoohVKh5jQD7izaA1zQMsnpxsolfDsxs9CtNifjWKnjFkzNdkLoiNAtPkTdCfgw3+r1Cofhi/VAs/24pdihLybhWGS4GaBvI9/+vatXWrG0rZ810WkKUlDPAUOVjDnjSIS9M9dkzOlp26vr6lX44W10rnnY4+VTON+bxyU4UNPMjd1QU1qRC7VuuAHTD5tsZ10g5i3v3U3Xz3fAjEzE4ztTIrVXLak6keDUt5V96Wu+57KP48YVkT8GlwwLl4nXo7ss9/kfg+8U3jNuiw2BqfvnfW+p5WQSQJpZ/pX0A838zNbLD0s0P3o+7T8hU9MU2eW9RFtaUxlFmJpniEqswmldvGnITzkdaJy2YGLVYmr9vPRqTV0QusQAK02dtqzO6DTHSf+qfCJpISQsbwABvhGEldlhILH0iinNlwxPaXFRohL97vUu+RhzJKHgOCIplVWiJKPvuIJUZmDBZwJkLcY6ROMfTlPRQjzTxQ/sh6GkfMmKrE8fP0kP0i0BvVBWC6s+GhkwMZxwccTP2mBtwtpa9pOYIGrPOQuaRIYWWbDgGFsG5FU9KMnnI4igy65of+dvb9k6E="
          }
        }
        """;

    public const string JsonV3 = """
        {
          "app": "ApexAuth",
          "version": 3,
          "slots": {
            "password": {
              "kdf": "argon2id",
              "memoryKiB": 64,
              "passes": 1,
              "lanes": 1,
              "salt": "Am4OCItU3Mq3zV1u/GgOLA==",
              "nonce": "pxfj//Au/qIbOwDGs1POvs3WMqW8fa45",
              "wrappedKey": "O02RhTw/J6z0rJ9dujjtAsOAObgHq9cWj31Biihs/XVWLat70XYq4JJtFxQ89eK+"
            },
            "hello": {
              "kdf": "hkdf-sha256",
              "challenge": "l99SYdjBZ2QhtBaioGSqXshTZqw1rv1lSM0eJ7bkQ98=",
              "nonce": "uvsYPy0FaRazxotHngOjXqH13Pc9abbj",
              "wrappedKey": "FWltomlW/iNHiFypiTD/V80cBnorc6SP280GQaIbQ50hQC1xJTynZmr2xs9vFQXo"
            },
            "recovery": {
              "kdf": "x25519-hkdf-sha256",
              "publicKey": "PeyTgqW1xuVkzNnt1RdL6ZnV4QmQrYcVCRDdiM+IJ3Q=",
              "ephemeralKey": "Zy0rIXrh5+bI/CQt2nRPUo0la2dhDaUq/s/B9op0ZUg=",
              "nonce": "OYBJcsZd4DVoQonaxdnYwh38T9KJuY9m",
              "wrappedKey": "6PBBw4xQzwv253Ve4dN/MOD46J6XHopx4Zrl8Gu8B3Mfi1+XnFVOHDk3RhW47EYP"
            }
          },
          "payload": {
            "nonce": "5hzr9Ye0H7UFHLOPY16K7DaMHzv/YKoD",
            "ciphertext": "6AB6WJVm9/dh9Gf6+vwwsVH5RQmyFFOJKGshvg/C5ySK61lyrKLGCcQx7kO/Q6Uw5Z+4WtiFw6re86U0F6M9AYNkOkNfFOdg8HEYHyP0PjYbptWLSK1tEC1xehDBjL4N3Qc53gJoxaPi7CWscWBpdAE5A0I7c35XzpM6jBqmcGNcKI9Li7ldjyeZV/YUnGyYmvIX5lFrbfsJKN7OW1hpAebma4CzNCim/oJOJ85DQka/kXAMECuaNOGcJ0GoPMKXoUshAOH43iBxeC0Bjh95tC6YC76VQwd/0NBwePBypDnsrrm80g9HbUj0/Mh4BBSgyOKa9JOWXIOwT0yKl7oHZrlkUed2PuEE2ixkrh292DJjOsPTcOK3H6orZWk7BPGBmqzXB8dC04ewGtcfaCHPk6kenzvlqritqh+Lt0fXpTCPFVDwe/06l4mHgwfj9Ye/FVJcs+hUeMvisidjpEe+e+2pT1R01HUix0TR5K1CiusDSurWdrlXI3+TtSN+QeZdw4zHC6AZLUsCn9blXfOtwPKuaPSvuGuUtx/wLQ5kCDt0NaYh3HqTArITqkhCwrss5YJPMiyb+ipTzPBbVXK02AB8+DM/jFMYlbkjD4Cp7QNaAserLLkipPdC7ows2KqIz2EF7k+V85IBLLoyOiTdhtThHJ5IHsUPPRwzlqm07JFwRv3e5uRm/fsd3w/XCxoZdrMwjRsNqIQjjCDoYcc8MgXWPW4SrOvVxgsv1/dqIO8rSgK8h5BFLRRPQmES7Wo87I6p7kG9+dZ8+bMGUheRgJP9EmM5HxoE20EQxcUsSpo5lfDk79zz7n7xP6e2rz4veKW6KHxR/wtmcBUoaP5kFe9in4xZGxvI+AGHl6SDU+7UT66z/tWcsH70pJPiDvdLTnLiEjlaPUvQVgxkZ7MH07gK5e0kSC7IC6Z8rOfpoCACYvcupdLEEy5U1LiReZkplrEMSRDzlYBaaJVzjgN5V743UUJ9kQc/Z4YXpbq0JnR9057PAfhSzCEMhqDV16PuTXpBNLyN2DAEi86vltQN6j+JamnaAfYhjbeOxj/eQzQ7si19GAc/AfvkyT7RmbqQNPnSFfsWzahyfH2AMI/8S52SKyxse31j72UimmAPONl1H7k4mVaHrag3CWX10h6z5jApAXP2yzjcFv/omr9PdCDnTmzVtYu2/JyHlV0g5ykTvjkYAGaH9LET7tT72I8gN+fiQkQNbwx0273q/HdrOkiq6crBk8xTeVgRqkGLQqK49mN/CfQMtOzqgNcd8DGueOWEXADujSawLd1kMlTvE8E3qdzPF5AQyA8gq3QtIJH4erdTQwP6g/ZPbW+ZQFzJiB5D5VTsxjr+sVlCS/KNek0AGH1tB8Bfwa6A/WLNps0="
          }
        }
        """;
}
