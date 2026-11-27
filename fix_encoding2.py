import os

path = "C:/Users/Vhaldriis/projects/capri-cleaned/app"

for root, dirs, files in os.walk(path):
    for f in files:
        if f.endswith('.cs'):
            full_path = os.path.join(root, f)
            with open(full_path, 'rb') as fh:
                data = fh.read()
            # Check if file has UTF-8 BOM or is valid UTF-8 without BOM
            is_utf8 = False
            if data[:3] == b'\xef\xbb\xbf':
                is_utf8 = True
            else:
                try:
                    text = data.decode('utf-8')
                    is_utf8 = True
                except UnicodeDecodeError:
                    pass
            
            if is_utf8:
                # Read as UTF-8 and write as Windows-1251, replacing unencodable chars
                try:
                    text = data.decode('utf-8-sig' if data[:3] == b'\xef\xbb\xbf' else 'utf-8')
                    # Replace characters that can't be encoded in Windows-1251
                    text = text.encode('windows-1251', errors='replace').decode('windows-1251')
                    with open(full_path, 'wb') as fh:
                        fh.write(text.encode('windows-1251'))
                    print(f"Converted to Windows-1251: {full_path}")
                except Exception as e:
                    print(f"Error converting {full_path}: {e}")
            else:
                print(f"Already Windows-1251: {full_path}")

print("Done!")