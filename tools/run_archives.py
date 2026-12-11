"""Build bounded, flat archives for a Windows run."""
import pathlib
import zipfile


LIMIT = 200 * 1024 * 1024


def build(ids, inputs, have, runner, output, limit=LIMIT):
    inputs, output = pathlib.Path(inputs), pathlib.Path(output)
    expected = [(name, (inputs / name).stat().st_size) for name in ids]
    files = [(inputs / name, name) for name, size in expected
             if have.get(name) != size]
    # an iPart factory's members live in a folder named after it (A26a-block/A26a-block-02.ipt) and the
    # assemblies reference the member: send those folders too, under their folder name (not as recipes)
    for name in ids:
        folder = inputs / pathlib.Path(name).stem
        if name.endswith('.ipt') and folder.is_dir():
            for member in sorted(folder.glob('*.ipt')):
                rel = folder.name + '/' + member.name
                expected.append((rel, member.stat().st_size))
                files.append((member, rel))
    manifest = output / 'ids.txt'
    manifest.write_text('\n'.join(ids) + '\n')
    files += [(manifest, 'ids.txt'), (pathlib.Path(runner), 'run-parts.ps1')]
    expected += [(name, path.stat().st_size) for path, name in files[-2:]]
    archives = []
    batch = []

    def write(path, entries, mode='w'):
        with zipfile.ZipFile(path, mode, zipfile.ZIP_DEFLATED) as archive:
            for source, name in entries:
                archive.write(source, name)

    for entry in files:
        path = output / ('parts-%03d.zip' % len(archives))
        write(path, [entry], 'a' if batch else 'w')
        if path.stat().st_size > limit:
            if not batch:
                raise ValueError('input exceeds archive size limit: ' + entry[1])
            write(path, batch)
            archives.append(path)
            batch = []
            path = output / ('parts-%03d.zip' % len(archives))
            write(path, [entry])
            if path.stat().st_size > limit:
                raise ValueError('input exceeds archive size limit: ' + entry[1])
        batch.append(entry)
    if batch:
        archives.append(path)
    return archives, expected


if __name__ == '__main__':
    import sys
    ids_file, inputs, have_file, runner, output = sys.argv[1:]
    have = {}
    for line in pathlib.Path(have_file).read_text().splitlines():
        name, separator, size = line.rpartition(' ')
        if separator and size.isdigit():
            have[name] = int(size)
    archives, expected = build(pathlib.Path(ids_file).read_text().splitlines(),
                               inputs, have, runner, output)
    # name<TAB>size per line: uploaded as one small file and checked on the machine (a long inline list would pass the command-line limit)
    pathlib.Path(output, 'expected.txt').write_text(''.join('%s\t%d\n' % pair for pair in expected))
    for path in archives:
        print(path)
