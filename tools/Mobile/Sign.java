import com.android.apksig.ApkSigner;
import com.android.apksig.ApkVerifier;
import java.io.*;
import java.security.*;
import java.security.cert.X509Certificate;
import java.util.Collections;

class Sign {
    public static void main(String[] args) throws Exception {
        KeyStore keystore = KeyStore.getInstance("PKCS12");
        char[] pass = System.getenv("TEST_PASS").toCharArray();
        try (InputStream stream = new FileInputStream("test.p12")) { keystore.load(stream, pass); }
        ApkSigner.SignerConfig key = new ApkSigner.SignerConfig.Builder("test",
            (PrivateKey) keystore.getKey("test", pass),
            Collections.singletonList((X509Certificate)keystore.getCertificate("test"))).build();
        File output = new File(args[0]);
        new ApkSigner.Builder(Collections.singletonList(key)).setInputApk(new File("base.apk"))
            .setOutputApk(output).setMinSdkVersion(26).setV1SigningEnabled(false)
            .setV2SigningEnabled(true).setV3SigningEnabled(true).setV4SigningEnabled(false).build().sign();
        ApkVerifier.Result result = new ApkVerifier.Builder(output).build().verify();
        if (!result.isVerified()) throw new Exception(result.getAllErrors().toString());
        System.out.println("Verified v2=" + result.isVerifiedUsingV2Scheme() + " v3=" + result.isVerifiedUsingV3Scheme());
    }
}
