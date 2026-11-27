import os
path = "C:/Users/Vhaldriis/projects/capri-cleaned/app"
for f in os.listdir(path):
    if f.endswith('.cs'):
        full = os.path.join(path, f)
        size = os.path.getsize(full)
        print(f"{f}: {size} bytes")