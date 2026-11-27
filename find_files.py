import os
path = "C:/Users/Vhaldriis/projects/capri-cleaned/app"
for root, dirs, files in os.walk(path):
    for f in files:
        if 'Safety' in f:
            print(os.path.join(root, f))