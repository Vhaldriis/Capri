import os

path = "C:/Users/Vhaldriis/projects/capri-cleaned/app"

for root, dirs, files in os.walk(path):
    for f in files:
        if f.endswith('.cs'):
            full_path = os.path.join(root, f)
            with open(full_path, 'rb') as fh:
                data = fh.read()
            # Check if file has UTF-8 BOM
            if data[:3] == b'\xef\xbb\xbf':
                print(f"Has UTF-8 BOM: {full_path}")
                # Read as UTF-8 and write as Windows-1251
                text = data.decode('utf-8-sig')
                with open(full_path, 'wb') as fh:
                    fh.write(text.encode('windows-1251'))
                print(f"  -> Converted to Windows-1251")
            else:
                # Try to read as UTF-8 without BOM
                try:
                    text = data.decode('utf-8')
                    print(f"UTF-8 without BOM: {full_path}")
                    # Write back as Windows-1251
                    with open(full_path, 'wb') as fh:
                        fh.write(text.encode('windows-1251'))
                    print(f"  -> Converted to Windows-1251")
                except UnicodeDecodeError:
                    # Already Windows-1251 or other encoding
                    pass

print("Done!")