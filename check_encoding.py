import os

path = "C:/Users/Vhaldriis/projects/capri-cleaned/app"

for root, dirs, files in os.walk(path):
    for f in files:
        if f.endswith('.cs'):
            full_path = os.path.join(root, f)
            with open(full_path, 'rb') as fh:
                data = fh.read()
            try:
                text = data.decode('utf-8')
                # Check if it looks like valid Russian text (no mojibake)
                # Look for common Russian words encoded incorrectly
                if '�' in text or 'ð¾' in text.encode('utf-8').decode('latin-1', errors='replace'):
                    print(f"POSSIBLE ENCODING ISSUE: {full_path}")
            except UnicodeDecodeError:
                print(f"NOT UTF-8 (likely Windows-1251): {full_path}")