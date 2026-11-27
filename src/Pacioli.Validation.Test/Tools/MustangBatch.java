import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.List;
import java.util.stream.Collectors;
import java.util.stream.Stream;

import org.mustangproject.validator.ZUGFeRDValidator;

/*
 * Validates each XML and PDF file of a folder with the Mustang validator and writes the
 * report of each file to a second folder (same relative path, ending ".report.xml").
 * A report that exists stays as it is, thus a stopped run can go on.
 *
 * Use (Java 17 or later, the shaded jar of the Mustang validator):
 *
 *   javac -cp validator-<version>-shaded.jar MustangBatch.java
 *   java -cp "validator-<version>-shaded.jar;." MustangBatch <sample folder> <report folder>
 *
 * See README.md of this project.
 */
public class MustangBatch {
    public static void main(String[] args) throws Exception {
        Path samples = Paths.get(args[0]).toAbsolutePath();
        Path reports = Paths.get(args[1]).toAbsolutePath();

        List<Path> files;
        try (Stream<Path> walk = Files.walk(samples)) {
            files = walk.filter(Files::isRegularFile)
                .filter(p -> {
                    String name = p.getFileName().toString().toLowerCase();
                    return name.endsWith(".xml") || name.endsWith(".pdf");
                })
                .sorted()
                .collect(Collectors.toList());
        }

        int index = 0;
        for (Path file : files) {
            index++;
            Path report = reports.resolve(samples.relativize(file).toString() + ".report.xml");
            if (Files.exists(report)) {
                continue;
            }
            Files.createDirectories(report.getParent());

            long start = System.currentTimeMillis();
            String result;
            try {
                result = new ZUGFeRDValidator().validate(file.toString());
            } catch (Throwable e) {
                result = "<crash>" + e + "</crash>";
            }
            Files.writeString(report, result);
            System.out.println(index + "/" + files.size() + " " + (System.currentTimeMillis() - start) + "ms " + file);
        }
    }
}
